# AUD-003: Repair sounds for the maintenance staff
Status: Integrated

## Goal
Maintenance workers now walk to broken equipment, kneel at a table or stand at a wall TV, and repair it for 4–9 s with a spanner. Today the game plays a synthetic placeholder: two or three thin clicks. This set makes the repair sound like real hands-on work: a ratchet spanner turning, a few knocks on metal and wood, and the toolbox being put down and picked up.

## What the game will play (so you know the context)
- **While repairing:** one tool sound every **0.55–1.1 s** (random), for 4–9 s. The game picks a random variant each time, and alternates ratchet turns with the odd knock.
- **Heard only nearby:** within about 12 m of the player in walk mode (third person, so 2–5 m away), or 14 m of the tycoon camera. So the sounds are heard close up and must not be harsh at 2 m.
- **Toolbox:** put down once when the worker arrives, picked up once when they leave.
- **Mix:** they play over table-tennis rallies (AUD-001 `ball_*`) and the hall ambience. They should sit a little under `ball_bat`, not cut through like UI sounds.

## Inputs
- `AGENTS.md` (your rules). No Unity or C# changes.
- Your AUD-001 pipeline in `ArtSource/Audio/` (`scripts/`, `sources/licences.md`): reuse it.
- Allowed sources (same as AUD-001):
  - **CC0 only:** e.g. Kenney audio packs, or other clearly CC0 libraries you can download without an account;
  - **or your own work:** synthesis (Python with numpy; Blender 5.2.3's bundled Python has numpy), processing with `ffmpeg` (`/usr/bin/ffmpeg`).
- Not allowed: CC-BY or other attribution / non-commercial licences, ripped game audio, AI audio generators, paid packs, any service that needs an account or spends credits.
- Record the source and licence of **every** file.

## Outputs (all under `ArtSource/Audio/`)
- `export/<name>.wav`: the sounds in the table below.
- `scripts/`: whatever builds them (reproducible, headless). Extend the AUD-001 script or add `build_repair_sounds.py`.
- `sources/licences.md`: one new row per output file (source URL or "original synthesis", licence, processing).
- `review/` (git-ignored):
  - `AUD-003_all.wav`: every new sound in table order with 0.5 s gaps.
  - `AUD-003_repair_demo.wav`: 20 s.
    - 0–1 s: `toolbox_down`.
    - Then 8 s of repairing (a tool sound every 0.55–1.1 s, random variants, roughly 3 ratchets to 1 knock).
    - Then `toolbox_up`.
    - All over the AUD-001 `amb_hall_loop` and one table rallying at 6 m (AUD-001 `ball_*` at −8 dB). The repair is at 2–3 m, at full level.
  - `AUD-003_checks.json`: per file: duration, sample rate, channels, peak dBFS, integrated LUFS (ffmpeg `ebur128`).

## Sounds
| Name | Variants | What | Length |
|---|---|---|---|
| `tool_ratchet_01…06` | 6 | A hand ratchet spanner turning a bolt: a quick run of 3–8 fine metallic ratchet clicks (the pawl), sometimes ending in a slightly duller "bite" as the bolt tightens. Vary the click count, speed and pitch. | 0.2–0.6 s |
| `tool_knock_01…04` | 4 | Short knocks while working: a spanner tapping a steel table leg (2), a knuckle / rubber mallet on the wooden table frame (2). Dull, not ringing. | 0.08–0.3 s |
| `toolbox_down` | 1 | A metal toolbox set down on a sports floor: soft thud, tools rattle inside briefly. | 0.3–0.8 s |
| `toolbox_up` | 1 | Picking it up: handle clack, short tool rattle. | 0.2–0.6 s |

## Specs
- **Format:** WAV, 48 kHz, 16-bit, **mono**. Trim silence to ≤ 5 ms before the attack.
- **Loudness:**
  - peak −1 dBFS at most;
  - the variants of one sound within ±2 dB of each other;
  - `tool_ratchet` and `tool_knock` about **3 dB under** AUD-001's `ball_bat` (measure against your AUD-001 files);
  - `toolbox_*` about 2 dB under the ratchet.
- **Character:** realistic, dry (no long reverb tails). Not harsh up close: no piercing high-frequency ring, no clipping. No voices, no music.
- **Naming:** exactly as in the table (lowercase, two-digit variant numbers). Do not change or overwrite any AUD-001 file.

## Done when
- [ ] All 12 files exist in `export/` with the specified format, checked by your script in `AUD-003_checks.json`.
- [ ] Loudness within the specs (any exception explained).
- [ ] `licences.md` covers every new file. Only CC0 or original synthesis.
- [ ] `AUD-003_all.wav` and `AUD-003_repair_demo.wav` rendered. If you can't play audio, describe how you checked variation, clipping and the mix level numerically.
- [ ] Result section filled. Status `Done (Codex), awaiting Claude review`.

## Notes
No Blender needed unless you use its Python for numpy. If you do: one headless process at a time, and make sure it exits. Unity is open and the PC has limited memory.

## Result (Codex fills in)

Completed 2026-12-10. Delivered 12 original synthesized repair sounds and both review renders.

### Files written

Paths are relative to `ArtSource/Audio/`.

- `export/tool_ratchet_01.wav` through `tool_ratchet_06.wav` contain strokes of 3–8 pawl contacts. Spacing and pitch vary, and variants 02, 04 and 06 end with a damped bolt bite.
- `export/tool_knock_01.wav` and `tool_knock_02.wav` are damped steel taps. `export/tool_knock_03.wav` and `tool_knock_04.wav` are wood frame knocks.
- `export/toolbox_down.wav` starts with a floor thud. `export/toolbox_up.wav` starts with a handle clack. Each has a separate sequence of diminishing tool rattles.
- `scripts/build_repair_sounds.py` builds and verifies the exports and review renders with NumPy and ffmpeg. `scripts/audio_common.py` contains the shared AUD-001 synthesis and WAV utilities. The original `scripts/build_audio.py` uses the shared module and scopes its checks and provenance updates to AUD-001.
- `sources/licences.md` records each new file and its processing.
- `review/AUD-003_all.wav` contains the clips in handoff order with 11 gaps of exactly 0.500 s.
- `review/AUD-003_repair_demo.wav` contains the toolbox set-down at 0.12 s, seven ratchet turns and three knocks during the 1–9 s work window, and the toolbox lift at 9.0 s. Tool onsets are 0.60250–1.03894 s apart. The demo uses a single rally of 25 bat hits and 25 table bounces at −8 dB, with the hall bed and nearby repair sounds at unity gain.
- `review/AUD-003_checks.json` (18,861 bytes) records per-WAV format, duration, measured peak, integrated LUFS, RMS, clipping and checksums, plus the reel index and demo event schedule.

### Numbers

All 14 WAVs are uncompressed mono PCM16 at 48,000 Hz.

| Group | WAVs | Duration per file (s) | PCM peak (dBFS) | Total bytes |
|---|---:|---:|---:|---:|
| Ratchet | 6 | 0.222–0.505 | −6.200 to −5.050 | 207,912 |
| Knock | 4 | 0.117–0.158 | −6.050 to −5.150 | 52,688 |
| Toolbox down | 1 | 0.460 | −7.399 | 44,204 |
| Toolbox up | 1 | 0.360 | −7.800 | 34,604 |
| **Exports** | **12** | | | **339,408** |
| All-clips review | 1 | 9.030 | −5.050 | 866,924 |
| Repair demo | 1 | 20.000 | −4.400 | 1,920,044 |

Relative level targets use mean PCM peak, as in AUD-001. The six AUD-001 bat
exports average −2.600 dBFS. Ratchet and knock each average −5.600 dBFS,
3.000 dB lower. The toolbox averages −7.599 dBFS, 1.999 dB below the ratchet.
Ratchet, knock and toolbox peak spreads are 1.150, 0.900 and 0.401 dB respectively.

### QA actually run

Run from the repository root with
`OPENBLAS_NUM_THREADS=1 OMP_NUM_THREADS=1 python3 -B ArtSource/Audio/scripts/build_repair_sounds.py`.

- Build exited **0** with **12 exports, 0 failures and 9 measurement warnings**. Format and duration checks passed. All 14 WAVs had **0 clipped samples**. Maximum export attack delay was **0.104 ms** at −40 dB relative to each clip's peak.
- ffmpeg 6.1.1 `ebur128=peak=true` measured the delivered WAVs. The reel measured **−27.6 LUFS** and the demo **−26.8 LUFS**. Nine one-shots shorter than 400 ms returned **−70 LUFS**. The report retains those readings as tool output with one warning per clip. The minimum integration window makes those readings unsuitable for judging perceptual loudness.
- All clips within each family had distinct checksums. An independent PCM check found all 33 planned pawl contacts in the six ratchets, verified all 12 exact reel segments and all 11 silent gaps, and reconstructed the demo to within **1 PCM least significant bit**. The demo's isolated repair, rally and ambience peaks were **−5.050**, **−9.600** and **−15.653 dBFS**. The maximum measured share of export waveform energy above 6 kHz was **0.0515%**.
- An isolated rebuild reproduced all 12 new exports and three review deliverables byte for byte. Original and refactored AUD-001 builds in isolated copies produced **37 byte-identical WAVs** and the refactored build preserved the AUD-003 provenance section. Before-and-after SHA-256 matched for all **35 existing AUD-001 export files** in the project.

### Source assets and licences

All 12 new sounds are original modal and shaped-noise synthesis dedicated under
**CC0-1.0**. The demo reuses the existing CC0-1.0
`ball_bat_01.wav` through `ball_bat_06.wav`, `ball_table_01.wav` through
`ball_table_06.wav` and `amb_hall_loop.wav` from AUD-001. These are the only
source audio assets used.

### Open review items

Listening was unavailable. The numerical checks cover variation, timing,
clipping and mix levels. Subjective realism, comfort at close range and
in-game playback remain for Claude's review.

## Review (Claude fills in)

**2026-12-10, Claude: accepted and integrated.**
- **Re-checked independently** with my own pure-Python script:
  - all 12 files are 48 kHz / 16-bit / mono, onsets ≤ 0.1 ms, no DC offset;
  - peaks: ratchet −5.05 to −6.2 dBFS, knocks −5.15 to −6.05, toolbox −7.4 / −7.8 (bat −3.6), so about 3 dB under the bat, as asked;
  - brightness (zero crossings): ratchet ~690–900 Hz, brighter than the bat (~540); knocks 100–315 Hz, dull.
- **Licences:** original synthesis, CC0.
- **Not done:** listening (neither Codex nor Claude can play audio). The user judges it in game.
- **Integration:**
  - The files are copied to `Assets/Trainoro/Art/Audio/`.
  - New `Sfx.ToolKnock / ToolboxDown / ToolboxUp`, and `Sfx.Tool` now maps to `tool_ratchet_`. Update Audio mapped Tool 6, ToolKnock 4, ToolboxDown 1, ToolboxUp 1.
  - The crew plays a knock about one tool turn in four, the toolbox down when set up and up when leaving (only when audible).
  - The placeholders remain the fallback. `AudioTests` no longer exempts Tool.

