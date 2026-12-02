#!/usr/bin/env python3
"""AUD-002: sequential, offline processing. Run with Python 3; requires ffmpeg/ffprobe.

Original downloads are immutable. Re-running replaces only generated files.
No concurrent workers; ffmpeg uses one codec/filter thread.
"""
import array
import hashlib
import json
from pathlib import Path
import re
import subprocess
import sys
import wave

ROOT = Path(__file__).resolve().parents[1]
TRACKS = [
    dict(id="music_calm_01", title="Serenade Guitar", author="Alex McCulloch (Pro Sensory)",
         original="Serenade.wav", source_url="https://opengameart.org/content/serenade-guitar",
         download_url="https://opengameart.org/sites/default/files/Serenade.wav",
         sha256="4488ce8a1ca7752909a18c3b9a7554ae19ce9829914eb08a43821cfba87e81b6"),
    dict(id="music_calm_02", title="Just you and me Guitar", author="Alex McCulloch (Pro Sensory)",
         original="Just you and me_2.mp3", source_url="https://opengameart.org/content/just-you-and-me-guitar",
         download_url="https://opengameart.org/sites/default/files/Just%20you%20and%20me_2.mp3",
         sha256="9e541c7e797a8fec766e952e0549134cca945ff038a97f32ddb19b75b67ae9f1"),
]


def ffmpeg(args):
    p = subprocess.run(["/usr/bin/ffmpeg", "-hide_banner", "-nostdin", "-y",
                        "-threads", "1", "-filter_threads", "1", *map(str, args)],
                       capture_output=True, text=True, check=True)
    return p.stderr


def measure(path, prefix):
    log = ffmpeg(["-i", path, "-af", "loudnorm=I=-20:TP=-1:LRA=11:print_format=json", "-f", "null", "-"])
    (ROOT / "review" / (prefix + "_loudness.log")).write_text(log)
    return json.loads(re.search(r'\{\s*"input_i".*?\}', log, re.S).group())


def bounds(path):
    # -60 dBFS sample peak, either channel. Stream blocks to bound memory use.
    first = last = None
    with wave.open(str(path), "rb") as w:
        assert (w.getframerate(), w.getnchannels(), w.getsampwidth()) == (48000, 2, 2)
        total = w.getnframes()
        offset = 0
        while raw := w.readframes(48000):
            samples = array.array("h", raw)
            if sys.byteorder != "little":
                samples.byteswap()
            for i in range(0, len(samples), 2):
                if max(abs(samples[i]), abs(samples[i + 1])) > 32.768:
                    frame = offset + i // 2
                    if first is None:
                        first = frame
                    last = frame
            offset += len(samples) // 2
    assert first is not None, "Silent file"
    return first, last + 1, total


def crop(source, target, start, end):
    with wave.open(str(source), "rb") as src, wave.open(str(target), "wb") as dst:
        dst.setparams(src.getparams())
        src.setpos(start)
        remaining = end - start
        while remaining:
            n = min(remaining, 48000)
            dst.writeframesraw(src.readframes(n))
            remaining -= n


def main():
    for folder in ["export", "review"]:
        (ROOT / folder).mkdir(parents=True, exist_ok=True)
    results = []
    excerpt_parts = []
    for track in TRACKS:
        name = track["id"]
        original = ROOT / "sources" / track["original"]
        assert hashlib.sha256(original.read_bytes()).hexdigest() == track["sha256"]
        decoded = ROOT / "review" / (name + "_decoded.wav")
        trimmed = ROOT / "review" / (name + "_trimmed.wav")
        faded = ROOT / "review" / (name + "_faded.wav")
        normalized = ROOT / "review" / (name + "_normalized.wav")
        output = ROOT / "export" / (name + ".wav")
        ffmpeg(["-i", original, "-map", "0:a:0", "-map_metadata", "-1", "-ar", "48000", "-ac", "2", "-c:a", "pcm_s16le", decoded])
        start, end, total = bounds(decoded)
        crop(decoded, trimmed, start, end)
        duration = (end - start) / 48000
        # Conservative tail fade for both tracks, plus 5 ms onset protection.
        ffmpeg(["-i", trimmed, "-af", f"afade=t=in:d=0.005,afade=t=out:st={duration - .5}:d=0.5",
                "-c:a", "pcm_s16le", faded])
        measured = measure(faded, name + "_pass1")
        normalizer = ("loudnorm=I=-20:TP=-1:LRA=11:linear=true:"
                      f"measured_I={measured['input_i']}:measured_TP={measured['input_tp']}:"
                      f"measured_LRA={measured['input_lra']}:measured_thresh={measured['input_thresh']}:"
                      f"offset={measured['target_offset']}:print_format=json")
        log = ffmpeg(["-i", faded, "-af", normalizer, "-ar", "48000", "-ac", "2", "-c:a", "pcm_s16le", normalized])
        (ROOT / "review" / (name + "_pass2.log")).write_text(log)
        a, b, n = bounds(normalized)
        # Keep 5 ms of edge padding, comfortably inside the 50 ms limit.
        a, b = max(0, a - 240), min(n, b + 240)
        crop(normalized, output, a, b)
        final = measure(output, name + "_final")
        probe = subprocess.run(["/usr/bin/ffprobe", "-v", "error", "-show_streams", "-show_format", "-of", "json", str(output)], capture_output=True, text=True, check=True)
        meta = json.loads(probe.stdout)
        stream = meta["streams"][0]
        first, stop, frames = bounds(output)
        result = dict(track, file="export/" + output.name, duration_seconds=frames / 48000,
                      sample_rate=int(stream["sample_rate"]), channels=stream["channels"],
                      bits_per_sample=stream["bits_per_sample"], codec=stream["codec_name"],
                      integrated_lufs=float(final["input_i"]), true_peak_dbfs=float(final["input_tp"]),
                      loudness_range_lu=float(final["input_lra"]), size_bytes=output.stat().st_size,
                      sha256_export=hashlib.sha256(output.read_bytes()).hexdigest(),
                      leading_silence_seconds=first / 48000, trailing_silence_seconds=(frames - stop) / 48000,
                      edge_threshold_dbfs=-60, original_trim_start_seconds=start / 48000,
                      original_trim_end_seconds=(total - end) / 48000,
                      excerpt_start_seconds=frames / 96000 - 15)
        result["pass"] = (result["sample_rate"] == 48000 and result["channels"] == 2
                          and result["bits_per_sample"] == 16 and abs(result["integrated_lufs"] + 20) <= 1
                          and result["true_peak_dbfs"] <= -1 and first / 48000 <= .05
                          and (frames - stop) / 48000 <= .05 and 90 <= frames / 48000 <= 240)
        assert result["pass"], result
        results.append(result)
        part = ROOT / "review" / (name + "_excerpt.wav")
        ffmpeg(["-ss", result["excerpt_start_seconds"], "-i", output, "-t", "30",
                "-af", "afade=t=in:d=0.01,afade=t=out:st=29.99:d=0.01", "-c:a", "pcm_s16le", part])
        excerpt_parts.append(part)
        for temp in [decoded, trimmed, faded, normalized]:
            temp.unlink()
        print(json.dumps(result), flush=True)
    excerpt = ROOT / "review" / "AUD-002_excerpts.wav"
    with wave.open(str(excerpt), "wb") as dst:
        dst.setnchannels(2)
        dst.setsampwidth(2)
        dst.setframerate(48000)
        for i, part in enumerate(excerpt_parts):
            if i:
                dst.writeframesraw(bytes(48000 * 2 * 2))
            with wave.open(str(part), "rb") as src:
                while raw := src.readframes(48000):
                    dst.writeframesraw(raw)
    excerpt_measurement = measure(excerpt, "AUD-002_excerpts")
    with wave.open(str(excerpt), "rb") as w:
        excerpt_duration = w.getnframes() / w.getframerate()
        assert excerpt_duration == len(TRACKS) * 30 + len(TRACKS) - 1
    checks = dict(task="AUD-002", date="2026-12-02", all_pass=all(r["pass"] for r in results),
                  ffmpeg_version=subprocess.run(["/usr/bin/ffmpeg", "-version"], capture_output=True, text=True, check=True).stdout.splitlines()[0],
                  listening_performed=False, musical_fit="Provisional: guitar/jazz metadata and calm collection; audible mood, instrumentation and tempo review pending.",
                  files=results, excerpts=dict(file="review/AUD-002_excerpts.wav", duration_seconds=excerpt_duration,
                                              gap_seconds=1, integrated_lufs=float(excerpt_measurement["input_i"]),
                                              true_peak_dbfs=float(excerpt_measurement["input_tp"])))
    (ROOT / "review" / "AUD-002_checks.json").write_text(json.dumps(checks, indent=2) + "\n")


if __name__ == "__main__":
    main()
