# AUD-002: Calm background music
Status: Integrated · approved by the user 2026-12-02 · Owner: Codex · Written by Claude 2026-12-02 · Milestone M6 · Decision DR-029 (quiet default mix), DR-022 D2 (CC0 only, no paid or AI-generated audio)

## Goal
The club should normally sound calm: light background music plus the button sounds. Rallies, steps and doors are now only heard when the player taps a person or a table (DR-029). The music plays for hours while someone manages their club, so it must be pleasant, unobtrusive and not tiring.

## What the game will do (context)
- 2–3 tracks play one after another in random order, never the same one twice in a row. Each track fades in and out over 2 s, so tracks don't need perfect loops.
- The game plays them in stereo, streamed from disk, at a player-set MUSIC level. Button sounds and the occasional focused rally play on top.

## Inputs
- `AGENTS.md` (your rules). No Unity or C# changes.
- **Allowed:** music released under **CC0 1.0 / public domain dedication** that can be downloaded **without an account**. For example, OpenGameArt filtered by CC0, or other clearly CC0 libraries. Check the licence on each track's own page, not just a site-wide claim.
- **Not allowed:**
  - CC-BY, CC-BY-SA, NC or any attribution licence;
  - "free to use" site licences (Pixabay, Mixkit, YouTube Audio Library and similar) that are not CC0;
  - AI music generators;
  - paid packs;
  - anything that needs an account, or spends credits.
- **Processing:** `ffmpeg` (`/usr/bin/ffmpeg`).
- **If you can't find 2 suitable CC0 tracks:** stop and report what you found, with links and licences. Don't substitute another licence or make up music.

## Musical brief
- **Mood:** light, calm, warm, a little positive. Background for a relaxed management game in a sports club.
- **Instruments:** soft piano, acoustic / clean electric guitar, mellow keys, light lo-fi or chill acoustic beats.
- **Tempo and length:** about 70–100 BPM; 1.5–4 min each.
- **Avoid:** vocals or speech, dramatic swells, heavy drums or bass drops, aggressive synths, sad / tense moods, and anything that sounds like a famous track.
- **Variety:** 2–3 tracks that fit together (similar loudness and mood) but are not near-identical.

## Outputs (all under `ArtSource/Audio/music/`)
- **`export/music_calm_01.wav` … `_03.wav`:**
  - 48 kHz, 16-bit, **stereo**;
  - −20 LUFS integrated (±1);
  - true peak ≤ −1 dBFS;
  - silence trimmed at start / end (≤ 50 ms), with a 0.5 s fade at the very end if the original ends abruptly.
- **`sources/`:**
  - the original downloads, unchanged;
  - `licences.md` with one row per track: title, author, source page URL, licence (with a link to the licence text), date downloaded, processing done.
- **`scripts/`:** the processing (reproducible, headless).
- **`review/` (git-ignored):**
  - `AUD-002_excerpts.wav`: 30 s from the middle of each track, in order, with 1 s gaps;
  - `AUD-002_checks.json`: per file: duration, sample rate, channels, integrated LUFS, true peak, and the source URL.

## Done when
- [ ] 2–3 tracks in `export/` meet the format and loudness specs (checked by your script, in `AUD-002_checks.json`).
- [ ] `licences.md` covers every track with a CC0 licence verified on the track's own page.
- [ ] Excerpts rendered. You checked them numerically (and by listening if you can).
- [ ] Result section filled. Status `Done (Codex), awaiting Claude review`.

## Notes
- Unity is open and the PC has limited memory: run one process at a time and make sure it exits.
- Claude integrates the tracks: copies them to `Assets/Trainoro/Art/Audio/Music/`, then runs Trainoro → Update Audio. Import as streamed Vorbis is already set up.

## Result (Codex fills in)

Completed 2026-12-02. Delivered two CC0 tracks, both by Alex McCulloch (Pro Sensory). Their individual track pages list CC0 and explicitly make attribution optional; original downloads succeeded anonymously without an account. No paid assets, other licences or AI generation used.

### Files written

All audio work is under `ArtSource/Audio/music/`:

- `export/music_calm_01.wav`, `export/music_calm_02.wav`.
- `sources/Serenade.wav`, `sources/Just you and me_2.mp3`: unchanged original downloads.
- `sources/serenade-guitar.html`, `sources/just-you-and-me-guitar.html`: source-page licence evidence.
- `sources/licences.md`: titles, authors, track URLs, CC0 legal-text links, download date, direct download URLs, processing, sizes and SHA-256 hashes.
- `scripts/process_music.py`: reproducible offline processing and verification; sequential FFmpeg workers, one codec/filter thread.
- `review/AUD-002_excerpts.wav`, `review/AUD-002_checks.json`; two individual excerpt WAVs and seven FFmpeg measurement logs. Review directory is ignored by the existing `.gitignore:85` rule.

### Numbers / actual QA

| Export / source title | Duration (s) | Format | Integrated LUFS | True peak (dBFS) | LRA (LU) | Bytes | Leading / trailing silence (ms) |
| --- | ---: | --- | ---: | ---: | ---: | ---: | --- |
| `music_calm_01.wav` / Serenade Guitar | 129.256417 | 48,000 Hz / 16-bit PCM / stereo | −20.00 | −8.40 | 3.0 | 24,817,276 | 1.583 / 5.000 |
| `music_calm_02.wav` / Just you and me Guitar | 97.996125 | 48,000 Hz / 16-bit PCM / stereo | −20.03 | −10.22 | 3.2 | 18,815,300 | 0.417 / 5.000 |

- Ran `python3 ArtSource/Audio/music/scripts/process_music.py`, exit 0, using FFmpeg 6.1.1 and FFprobe. `AUD-002_checks.json`: `all_pass: true`, both files `pass: true`.
- Measured the actual exported 16-bit WAVs after normalization and final trimming: format, 90–240 s duration, −20 ±1 LUFS, true peak ≤−1 dBFS, and ≤50 ms edge silence all passed. Silence is defined as per-frame stereo peak ≤−60 dBFS; the checks JSON records this threshold.
- Source SHA-256 assertions passed; input audio remains unchanged. Each export has a 5 ms onset fade and a 0.5 s tail fade before final edge trimming. No tempo adjustment, remixing or loop repetition.
- Combined excerpts: exactly 61.000 s (30 s from each track's middle, 1 s gap), −19.92 LUFS, −8.41 dBFS true peak. Excerpt starts are 49.628208 s and 33.998063 s in the exports. Excerpt-only 10 ms fades protect cut edges.
- This is audio work: Blender mesh QA does not apply and was not run. No Unity import, scene changes or playback tests were performed. Work ran sequentially and all processes exited.

### Source assets used

1. **Serenade Guitar — Alex McCulloch (Pro Sensory)**, https://opengameart.org/content/serenade-guitar — CC0 1.0 Universal; source `Serenade.wav` (22,814,532 bytes).
2. **Just you and me Guitar — Alex McCulloch (Pro Sensory)**, https://opengameart.org/content/just-you-and-me-guitar — CC0 1.0 Universal; source `Just you and me_2.mp3` (2,378,022 bytes).

Full licence record: `ArtSource/Audio/music/sources/licences.md`. No other assets used.

### Remaining review / limitations

- Listening was unavailable. Selection uses guitar/jazz metadata and the calm/relaxing collection; audible mood, absence of vocals, 70–100 BPM preference and variety between the two pieces need confirmation through the excerpts. BPM was not measured. Numerical checks do not establish musical suitability.
- The second source is lossy MP3; its WAV export preserves that source limitation.
- Claude should listen before accepting and importing. The requested review status denotes delivery for review, not audible approval.

## Review (Claude fills in)
_2026-12-02, Claude._ **Accepted; integrated.**
- **Licence:** checked myself in the saved OpenGameArt pages. Both list "License(s): CC0" (linking creativecommons.org/publicdomain/zero/1.0) and say "Attribution appreciated but not required". Both are in the "CC0 – Calm / Relaxing" collection, tagged Jazz / Guitar. Author: Alex McCulloch (Pro Sensory).
- **Re-measured** with ffprobe / ffmpeg ebur128: 48 kHz, 16-bit, stereo; 129.3 s and 98.0 s; −19.9 / −20.0 LUFS; peaks −8.4 / −10.2 dBFS. Within spec, and matches the Result section.
- **Only 2 tracks** (the brief allowed 2–3). With the no-repeat rule they simply alternate, which is fine to start with.
- **Not checked:** listening (mood, vocals, how well the two fit together). The second track's source is an MP3, as Codex noted.
- **Integration:**
  - copied to `Assets/Trainoro/Art/Audio/Music/`; imported as streamed stereo Vorbis q0.5 (preset in `AudioBankBuilder`);
  - Update Audio put both in `SoundBank.music`;
  - the fade is now a tested pure function (`AudioModel.MusicFade`).
- **Play Mode:** the music plays at MUSIC Medium even with SOUND low; fades in; after a track ends the other one follows. 204/204 EditMode tests, 0 errors.

