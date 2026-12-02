# AUD-002 music sources

Verified and downloaded 2026-12-02. Each track's own OpenGameArt page lists **CC0** and links to the CC0 1.0 deed. Its copyright notice explicitly makes attribution optional. Downloads succeeded through anonymous HTTPS requests with no login, cookies, account or payment. The original audio bytes are preserved unchanged beside this file; hashes are also enforced by the processing script.

| Export | Title | Author | Track's own source page | Licence / legal text | Date downloaded | Original download | Processing |
| --- | --- | --- | --- | --- | --- | --- | --- |
| `music_calm_01.wav` | Serenade Guitar | Alex McCulloch (Pro Sensory) | [Serenade Guitar](https://opengameart.org/content/serenade-guitar) | [CC0 1.0 Universal](https://creativecommons.org/publicdomain/zero/1.0/legalcode) | 2026-12-02 | [Serenade.wav](https://opengameart.org/sites/default/files/Serenade.wav) | Resample 44.1→48 kHz, retain stereo; trim edge silence at −60 dBFS; 5 ms onset fade and 0.5 s tail fade; two-pass −20 LUFS normalization; PCM 16-bit; final edge trim with up to 5 ms padding. |
| `music_calm_02.wav` | Just you and me Guitar | Alex McCulloch (Pro Sensory) | [Just you and me Guitar](https://opengameart.org/content/just-you-and-me-guitar) | [CC0 1.0 Universal](https://creativecommons.org/publicdomain/zero/1.0/legalcode) | 2026-12-02 | [Just you and me_2.mp3](https://opengameart.org/sites/default/files/Just%20you%20and%20me_2.mp3) | Decode MP3, resample 44.1→48 kHz, retain stereo; trim edge silence at −60 dBFS; 5 ms onset fade and 0.5 s tail fade; two-pass −20 LUFS normalization; PCM 16-bit; final edge trim with up to 5 ms padding. |

## Verification evidence

`serenade-guitar.html` and `just-you-and-me-guitar.html` are the anonymously downloaded track pages. Both contain a CC0 licence field and this notice: “Just include my name Alex McCulloch. Attribution appreciated but not required.” These are CC0 tracks with optional credit, not CC-BY tracks. The author and titles above are recorded for provenance.

| Original file | Bytes | SHA-256 |
| --- | ---: | --- |
| `Serenade.wav` | 22,814,532 | `4488ce8a1ca7752909a18c3b9a7554ae19ce9829914eb08a43821cfba87e81b6` |
| `Just you and me_2.mp3` | 2,378,022 | `9e541c7e797a8fec766e952e0549134cca945ff038a97f32ddb19b75b67ae9f1` |
| `serenade-guitar.html` | 24,236 | `fce9df7fb45ef800d107fe4bb6998b7176c78c894708b3e126bf74f1d7e0b856` |
| `just-you-and-me-guitar.html` | 22,154 | `6a57a834015fa11142420dd9c23048e960fb7ee39668e3c394bda8d65143afda` |

No additional source assets, sample packs, downloads or music generators were used. Both track pages date from September 2017. Selection is based on their guitar/jazz metadata and inclusion in the calm/relaxing collection; listening was unavailable, so audible mood, absence of vocals, tempo and musical variety remain for reviewer confirmation. BPM was not measured or changed. No claim is made that resampling the MP3 improves its source fidelity.

## Reproduce / review

From the repository root, run `python3 ArtSource/Audio/music/scripts/process_music.py` with system FFmpeg/FFprobe installed. It verifies source hashes, processes tracks sequentially, and measures the finished 16-bit files. It writes exports, raw FFmpeg measurement logs, checks JSON, individual review excerpts and the combined review WAV. Working PCM files are removed after each successful track. Only generated files are replaced on rerun.

`../review/AUD-002_checks.json` records final duration, format, LUFS, true peak, edge silence, source URLs, sizes and hashes. The 61 s `../review/AUD-002_excerpts.wav` contains 30 s centered on each track, in export order, separated by exactly 1 s of digital silence; excerpt-only 10 ms fades protect the cuts. The existing repository ignore rule excludes `review/` from Git. Audible review is pending; numerical checks passed.
