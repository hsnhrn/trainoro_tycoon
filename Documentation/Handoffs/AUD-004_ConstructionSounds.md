# AUD-004: Construction sounds
Status: Reviewed

## Goal
Building sites (CON-001: rooms, wall runs, hall upgrades) get builders who hammer, plaster and drill, plus a cement mixer that turns. These sounds play at the site, positioned in 3D (heard from 2–30 m), with a short cue when a building is finished.

## Inputs
- `AGENTS.md`. Your AUD-001 / AUD-003 pipeline and files in `ArtSource/Audio/` (for loudness matching).

## Outputs (all under `ArtSource/Audio/`)
- `export/<name>.wav`: the sounds in the table below.
- `scripts/build_construction_sounds.py` (reproducible, headless), or an extension of your existing script.
- `sources/licences.md`: one new row per output file (source URL or "original synthesis", licence, processing).
- `review/` (git-ignored):
  - `AUD-004_all.wav`: every new sound in table order, with 0.5 s gaps.
  - `AUD-004_site_demo.wav`, 25 s: the mixer loop at 6 m (−8 dB), one builder hammering (a strike every 0.35–0.6 s in bursts of 3–5, pauses of 1–2 s), a drill burst every 4–7 s, a saw once, then `build_done` at the end.
  - `AUD-004_checks.json`: per file, the duration, sample rate, channels, peak dBFS and integrated LUFS.

## Sounds
| Name | Variants | What | Length |
|---|---|---|---|
| `build_hammer_01…06` | 6 | A claw hammer hitting a nail into wood or a board on a wall: a solid knock with a short nail "tick". Vary the pitch and body. | 0.1–0.3 s |
| `build_drill_01…03` | 3 | A cordless drill or screwdriver: a short burst, spinning up and slowing. | 0.6–1.5 s |
| `build_saw_01…02` | 2 | A hand saw: 3–5 strokes through a plank. | 1.5–3 s |
| `build_trowel_01…03` | 3 | A trowel scraping plaster or mortar on a wall: a soft wet scrape. | 0.4–0.9 s |
| `build_mixer_loop` | 1 | A small electric cement mixer turning, with gravel tumbling in the drum. **Seamless loop.** | 4–8 s |
| `build_done` | 1 | A short, pleasant "finished" cue: a light two- or three-note chime, or a satisfying tool-down plus a soft chime. Not a fanfare. | 0.6–1.5 s |

## Specs
- **Format:** WAV, 48 kHz, 16-bit, **mono**. Trim silence to ≤ 5 ms before the attack (except the loop).
- **Loudness:**
  - peak −1 dBFS at most;
  - the variants of one sound within ±2 dB of each other;
  - `build_hammer` level with AUD-003's `tool_knock`;
  - the drill and saw about 2 dB under the hammer, the trowel 4 dB under;
  - `build_mixer_loop` 8 dB under the hammer (it plays continuously);
  - `build_done` about level with AUD-001's UI sounds.
- **Character:** realistic and dry (no long reverb tails), not harsh up close. No voices or music (the chime is the exception).
- **Naming:** exactly as in the table. Don't change or overwrite any existing file.

## Done when
- [ ] All 16 WAV files exist and meet the format and loudness specs (`AUD-004_checks.json`).
- [ ] The mixer loop has no click at its seam.
- [ ] Every file has a row in the licence list.
- [ ] The demo renders are in `review/`.
- [ ] The Result section is filled in.

## Result (Codex fills in)

Rendered 16 original CC0 sounds in 48 kHz mono PCM16. All automated checks passed. Seeded rebuilding produced byte-identical WAVs on the second run.

### Files written

- `ArtSource/Audio/export/` contains the six hammer hits, three drill bursts, two saw clips, three trowel clips, mixer loop and completion cue under the exact handoff names. The exports total **1,626,272 bytes**.
- `ArtSource/Audio/scripts/build_construction_sounds.py` builds the set and previews with NumPy and FFmpeg.
- `ArtSource/Audio/sources/licences.md` has an AUD-004 row for each of the 16 WAVs and the review and build outputs.
- `ArtSource/Audio/review/AUD-004_all.wav` is **24.433 s** and **2,345,612 bytes**, with **0.500 s** of digital silence between clips in table order. `AUD-004_site_demo.wav` is **25.000 s** and **2,400,044 bytes**, peaking at **−2.82 dBFS**. `AUD-004_checks.json` lists individual format, duration, attack, peak, LUFS and SHA-256 values.

### Loudness and timing

| Sound | Files | Duration (s) | Peak range (dBFS) | Mean comparable LUFS |
|---|---:|---:|---:|---:|
| Hammer | 6 | 0.132 to 0.193 | -6.92 to -4.18 | -27.67 |
| Drill | 3 | 0.770 to 1.330 | -18.23 to -17.73 | -29.63 |
| Saw | 2 | 1.740 to 2.230 | -12.69 to -11.95 | -29.70 |
| Trowel | 3 | 0.490 to 0.810 | -19.28 to -18.38 | -31.70 |
| Mixer | 1 | 6.000 | -21.77 | -35.70 |
| Finished | 1 | 0.880 | -9.20 | -22.00 |


- AUD-003's four tool knocks averaged **−27.68 comparable LUFS** and **−5.60 dBFS peak**. The new hammer hits averaged **−27.67 LUFS** and **−5.58 dBFS peak**. Relative to the hammer, drill and saw measure **−1.97 / −2.03 LU**, trowel **−4.03 LU**, and mixer **−8.03 LU**. The finish cue averages **−22.00 LUFS** against **−22.00 LUFS** for AUD-001's `ui_confirm`, `ui_cash` and `ui_goal`.
- Used integrated loudness for the relative levels to account for the longer sounds' sustain. FFmpeg's raw EBU R128 result returns **−70 LUFS** on the six hammer WAVs because they are shorter than the 400 ms analysis window. The report also measures each short clip and reference with enough trailing zero padding for one complete 400 ms block. The WAVs retain their original durations.
- All one-shot attacks cross the −40 dB-relative threshold within **0.521 ms**. The highest export peak is **−4.19 dBFS** and no clips contain clipped samples. The widest within-sound spread is **0.90 LU**. Every variant peak is within **1.40 dB** of its group's mean peak.
- The **288,000-sample** mixer loop synthesizes three drum turns over six seconds. The final and first PCM16 samples match exactly. The largest adjacent slope change at the seam is **1 PCM16 count**, below the interior 95th-percentile slope change of **28 counts**.
- The site demo applies **−8 dB** mixer gain for the 6 m position. It has eight hammer bursts of 3–5 strikes with **0.370–0.565 s** spacing and **1.234–1.774 s** between bursts. The five drill bursts are **4.93–5.44 s** apart. The saw enters at **13.97 s**, and the finish cue at **24.06 s**.

### Sources and open review

All sound material comes from seeded modal and shaped-noise synthesis. AUD-003's `tool_knock_01…04` and AUD-001's `ui_confirm`, `ui_cash` and `ui_goal` were read as level references. The existing `audio_common.py` and AUD-003 measurement helpers provide PCM I/O and QA. Subjective listening and Unity spatial playback remain for review. The shell had no audio playback device.

Rebuild from the repository root with:

```bash
OPENBLAS_NUM_THREADS=1 OMP_NUM_THREADS=1 python3 -B ArtSource/Audio/scripts/build_construction_sounds.py
```

## Review (Claude, 2026-12-11)
**Reviewed: accepted on the numbers.**
- **Format:** checked `build_hammer_01`, `build_mixer_loop` and `build_done` (48 kHz, mono, 16-bit; lengths 0.151 / 6.000 / 0.880 s), and read the Result's loudness table against the spec. Hammer level with `tool_knock` (−27.67 vs −27.68 LUFS); drill / saw −2 LU; trowel −4 LU; mixer −8 LU; the cue level with the UI sounds.
- **Not done yet:** listening (no audio device in this shell either). That happens in Unity during integration.
