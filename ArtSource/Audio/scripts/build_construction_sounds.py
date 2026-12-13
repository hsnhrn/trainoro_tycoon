#!/usr/bin/env python3
"""Build original CC0 AUD-004 sounds with NumPy and ffmpeg."""
import json
from pathlib import Path
import re
import subprocess
from tempfile import TemporaryDirectory

import numpy as np

from audio_common import SR, envelope, finish, insert, modes, noise, read, times, write
from build_repair_sounds import db, inspect_wave, load_export, peak

ROOT = Path(__file__).resolve().parents[1]
EXPORT = ROOT/"export"
REVIEW = ROOT/"review"
SEED = 418004
HAMMERS = [f"build_hammer_{i:02}" for i in range(1, 7)]
DRILLS = [f"build_drill_{i:02}" for i in range(1, 4)]
SAWS = [f"build_saw_{i:02}" for i in range(1, 3)]
TROWELS = [f"build_trowel_{i:02}" for i in range(1, 4)]
MIXER, DONE = "build_mixer_loop", "build_done"
KNOCK_REFS = [f"tool_knock_{i:02}" for i in range(1, 5)]
UI_REFS = ["ui_confirm", "ui_cash", "ui_goal"]
DEMO_SECONDS = 25
DEMO_MIXER_GAIN_DB = -8.0


def smoothstep(x):
    x = np.clip(x, 0, 1)
    return x*x*(3-2*x)


def gain(level):
    return 10**(level/20)


def hammer(rng, duration, pitch, thickness):
    t = times(duration)
    body = modes(t, np.array([146, 268, 437, 734, 1130])*pitch,
                 np.array([.026, .019, .011, .006, .004])*thickness,
                 [.89, .64, .37, .22, .11])
    body += .43*noise(rng, len(t), 120, 1950)*envelope(t, .008, .00066)
    ring = times(.041)
    nail = modes(ring, np.array([1850, 2680, 3790, 5140])*pitch,
                 [.0035, .0031, .0024, .0017], [.24, .20, .14, .06])
    nail += .52*noise(rng, len(ring), 1500, 5050)*envelope(ring, .00135, .00023)
    insert(body, nail, .0004)
    rebound = times(.046)
    insert(body, modes(rebound, [295*pitch, 684*pitch], [.010, .006], [.14, .09]),
           rng.uniform(.007, .015))
    return body


def drill(rng, duration, speed, load):
    t = times(duration)
    engage = .049 + .016*load
    coast = duration-.137-.055*load
    up = 1-np.exp(-t/engage)
    down = 1-smoothstep((t-coast)/(duration-coast))
    torque = 1-.17*load*np.sin(np.pi*smoothstep((t-.21)/(coast-.19)))**2
    rpm = speed*up*down*torque*(1+.012*np.sin(2*np.pi*27*t))
    phase = 2*np.pi*np.cumsum(rpm)/SR
    power = (1-np.exp(-t/.008))*down**1.45
    texture = (.70+.21*np.sin(2.4*phase+.3)+.09*np.sin(3.8*phase+1))
    motor = (.31*np.sin(phase)+.29*np.sin(3*phase+.8)+.20*np.sin(6*phase+1.6)
             +.09*np.sin(10*phase+.7)+.035*np.sin(15*phase))
    brushed = .44*noise(rng, len(t), 280, 4000)*texture
    casing = .088*noise(rng, len(t), 85, 400)*(1+.20*np.sin(phase))
    x = power*(motor+brushed+casing)
    trigger = times(.042)
    click = .32*noise(rng, len(trigger), 750, 3650)*envelope(trigger, .0057, .00048)
    click += modes(trigger, [515, 1370], [.006, .004], [.30, .19])
    insert(x, click, .0011)
    insert(x, click, min(duration-.050, coast+.066), .28)
    return x


def transient_grit(rng, t, lo, hi, speed):
    slow = noise(rng, len(t), 13, 61)
    body = noise(rng, len(t), lo, hi)
    grains = noise(rng, len(t), hi*.64, hi*1.52)
    phase = 2*np.pi*np.cumsum(speed)/SR
    intermittence = np.clip(.55+.16*slow+.19*np.sin(phase)+.10*np.sin(2.32*phase+.6), .06, 1.2)
    return intermittence*(.70*body+.32*grains)


def saw(rng, duration, starts, bite):
    x = np.zeros(len(times(duration)))
    for i, start in enumerate(starts):
        pull = i % 2 == 0
        length = min(.43 if pull else .305, duration-start-.008)
        t = times(length)
        u = t/length
        speed = (78+59*np.sin(np.pi*u))*rng.uniform(.89, 1.12)
        silhouette = smoothstep(t/.042)*(1-smoothstep((u-.39)/.61))
        teeth = transient_grit(rng, t, 340 if pull else 500, 3000*bite, speed)
        timber = noise(rng, len(t), 119, 565)*(.78+.20*np.sin(2*np.pi*15*t))
        stroke = silhouette*(teeth+.38*timber)
        if i == 0:
            stroke += .15*modes(t, [260, 730, 1240], [.026, .010, .008], [.7, .5, .18])
        insert(x, stroke, start, (1 if pull else .71)*rng.uniform(.89, 1.11))
    return x


def trowel(rng, duration, pressure):
    t = times(duration)
    u = t/duration
    acceleration = 18+35*np.sin(np.pi*u)
    wet = noise(rng, len(t), 95, 490)
    sand = transient_grit(rng, t, 430, 2060*pressure, acceleration)
    edge = noise(rng, len(t), 1070, 3030)*smoothstep((u-.17)/.40)
    pressure_shape = smoothstep(t/.068)*(1-smoothstep((u-.36)/.64))
    lip = .30*noise(rng, len(t), 360, 1850)*envelope(t, .017, .0012)
    x = lip+pressure_shape*((.50+.33*u)*wet+.37*sand+.088*edge)
    release = times(.043)
    insert(x, .12*noise(rng, len(release), 450, 1550)*envelope(release, .014, .0032),
           duration-.055)
    return x


def mixer(rng):
    # All tones and noise are periodic over exactly three drum turns at 30 rpm.
    t = times(6)
    turns = np.pi*t
    ripple = .028*np.sin(turns)+.012*np.sin(3*turns+.51)
    motor = (.39*np.sin(2*np.pi*50*t+ripple)+.34*np.sin(2*np.pi*100*t+2*ripple+.7)
             +.126*np.sin(2*np.pi*150*t+3*ripple+1.4)
             +.088*np.sin(2*np.pi*241*t+5*ripple)+.061*np.sin(2*np.pi*482*t+.48))
    fall = .47+.26*np.sin(turns+1.2)+.18*np.sin(2*turns-.8)
    gear = .15*noise(rng, len(t), 131, 820)*(1+.18*np.sin(6*turns))
    gravel = fall*(.37*noise(rng, len(t), 215, 1870)+.16*noise(rng, len(t), 780, 3680))
    x = motor*(1+.10*np.sin(turns-.21))+gear+gravel
    for _ in range(137):
        onset = rng.integers(len(t))
        amount = .24+.67*(.5+.5*np.sin(turns[onset]+1.2))**2
        pebble = times(rng.uniform(.012, .038))
        pitch = rng.uniform(.69, 1.38)
        clatter = modes(pebble, np.array([386, 774, 1460, 2390])*pitch,
                        [.010, .006, .0047, .0029], [.69, .37, .27, .12])
        clatter += .49*noise(rng, len(pebble), 485, 3770)*envelope(pebble, .0039)
        x[(onset+np.arange(len(pebble))) % len(x)] += clatter*amount*rng.uniform(.23, .62)
    x -= np.mean(x)
    # Choose a low-slope sample boundary in the same periodic signal.
    candidates = np.arange(1, SR//10)
    step = np.abs(x[candidates]-x[candidates-1])
    slope_change = np.abs(x[candidates+1]-x[candidates]-x[candidates-1]+x[candidates-2])
    seam = candidates[np.argmin(step+.28*slope_change)]
    return np.roll(x, -int(seam)), int(seam)


def chime():
    x = np.zeros(len(times(.88)))
    for onset, frequency, level, ring in [(0, 659.255, .76, .13), (.148, 987.767, .64, .17)]:
        t = times(.88-onset)
        note = modes(t, [frequency, frequency*2.005, frequency*2.995, frequency*4.12],
                     [ring, .075, .047, .026], [1, .23, .060, .032])
        note *= smoothstep(t/.0040)*(1-smoothstep((t-(.65-onset))/.18))
        insert(x, note, onset, level)
    return x


def integrated(path, minimum_window=False):
    """Use one full 400 ms block for comparisons with short impulses."""
    filters = "apad=whole_len=19200,ebur128" if minimum_window else "ebur128"
    command = ["/usr/bin/ffmpeg", "-hide_banner", "-nostdin", "-threads", "1",
               "-filter_threads", "1", "-i", str(path), "-af", filters, "-f", "null", "-"]
    result = subprocess.run(command, capture_output=True, text=True, check=True)
    found = re.findall(r"I:\s+(-?[\d.]+) LUFS", result.stderr)
    return float(found[-1])


def make_clips(work):
    rng = np.random.default_rng(SEED)
    dither = np.random.default_rng(SEED+1)
    ref = {}
    for name in KNOCK_REFS+UI_REFS:
        path = EXPORT/f"{name}.wav"
        ref[name] = dict(peak_dbfs=round(peak(load_export(name)), 3),
                         comparable_lufs=integrated(path, minimum_window=True))
    knock_peak = float(np.mean([ref[name]["peak_dbfs"] for name in KNOCK_REFS]))
    knock_level = float(np.mean([ref[name]["comparable_lufs"] for name in KNOCK_REFS]))
    ui_level = float(np.mean([ref[name]["comparable_lufs"] for name in UI_REFS]))
    clips, definitions = {}, {}

    def add(name, signal, target, limits, design, loop=False):
        path = work/f"{name}.wav"
        probe = work/"level_probe.wav"
        prepared = signal*gain(-4)/np.max(np.abs(signal)) if loop else finish(signal, -4)
        write(probe, prepared)
        amount = min(target-integrated(probe, minimum_window=True), -1.3-peak(prepared))
        write(path, prepared*gain(amount), rng=None if loop else dither)
        clips[name] = read(path)[0]
        definitions[name] = dict(duration_limits_s=limits, target_comparable_lufs=round(target, 3), **design)

    hammers = [(.151, .91, 1.04), (.132, 1.12, .90), (.177, .84, 1.12),
               (.149, 1.03, .98), (.193, .96, 1.17), (.141, 1.18, .92)]
    for name, spec, variation in zip(HAMMERS, hammers, [.12, -.44, .39, .03, -.29, .19]):
        add(name, hammer(rng, *spec), knock_level+variation, [.1, .3],
            dict(pitch_scale=spec[1], body_decay_scale=spec[2]))
    hammer_level = float(np.mean([integrated(work/f"{name}.wav", minimum_window=True) for name in HAMMERS]))
    for name, spec, variation in zip(DRILLS, [(.77, 89, .69), (1.09, 106, .95), (1.33, 78, .82)],
                                     [-.28, .34, -.06]):
        add(name, drill(rng, *spec), hammer_level-2+variation, [.6, 1.5],
            dict(rotor_nominal_hz=spec[1], load=spec[2]))
    for name, spec, variation in zip(SAWS, [(1.74, (0, .471, .836, 1.184), .97),
                                            (2.23, (0, .474, .818, 1.252, 1.661), .85)], [-.18, .18]):
        add(name, saw(rng, *spec), hammer_level-2+variation, [1.5, 3],
            dict(strokes=len(spec[1]), stroke_onsets_s=spec[1]))
    for name, spec, variation in zip(TROWELS, [(.49, .85), (.65, 1), (.81, .94)], [.32, -.21, -.11]):
        add(name, trowel(rng, *spec), hammer_level-4+variation, [.4, .9],
            dict(pressure=spec[1]))
    gravel, phase_origin = mixer(rng)
    add(MIXER, gravel, hammer_level-8, [4, 8],
        dict(drum_turns=3, phase_origin_frame=phase_origin, exact_period_frames=len(gravel)), loop=True)
    add(DONE, chime(), ui_level, [.6, 1.5], dict(note_hz=[659.255, 987.767]))
    return clips, definitions, ref, knock_peak, knock_level, ui_level


def make_reel(work, clips):
    gap = np.zeros(SR//2)
    segments = []
    index = []
    cursor = 0
    for name, signal in clips.items():
        index.append(dict(file=name+".wav", start_frame=cursor, frames=len(signal)))
        segments.extend((signal, gap))
        cursor += len(signal)+len(gap)
    write(work/"AUD-004_all.wav", np.concatenate(segments[:-1]))
    return index


def make_demo(work, clips):
    rng = np.random.default_rng(SEED+2)
    t = times(DEMO_SECONDS)
    mix = np.resize(clips[MIXER], len(t))*gain(DEMO_MIXER_GAIN_DB)
    mix *= smoothstep(t/.065)*(1-smoothstep((t-23.56)/.42))
    events = []

    def place(name, start, level=0):
        at = round(start*SR)/SR
        assert at+len(clips[name])/SR <= DEMO_SECONDS
        insert(mix, clips[name], at, gain(level))
        events.append(dict(file=name+".wav", time_s=at, gain_db=level))

    at = .47
    bursts = []
    previous = None
    for size in (4, 3, 5, 3, 4, 4, 3, 5, 3):
        strikes = []
        for i in range(size):
            name = rng.choice([n for n in HAMMERS if n != previous])
            place(name, at)
            strikes.append(events[-1]["time_s"])
            previous = name
            if i+1 < size:
                at += rng.uniform(.36, .595)
        bursts.append(strikes)
        at += rng.uniform(1.14, 1.85)
        if at+(.60*(size-1)) > 23.55:
            break

    for at, name in zip((1.62, 6.78, 12.22, 17.15, 22.40),
                        (DRILLS[0], DRILLS[2], DRILLS[1], DRILLS[2], DRILLS[0])):
        place(name, at)
    place(SAWS[1], 13.97)
    place(DONE, 24.06)
    write(work/"AUD-004_site_demo.wav", mix)
    return dict(seconds=DEMO_SECONDS, mixer_distance_m=6, mixer_gain_db=DEMO_MIXER_GAIN_DB,
                mixer_stops_s=23.98, hammer_bursts_s=bursts,
                events=sorted(events, key=lambda event: event["time_s"]))


def seam_checks(x):
    steps = np.diff(x)
    join = x[0]-x[-1]
    slope_error = max(abs(join-steps[-1]), abs(steps[0]-join))
    typical = np.percentile(np.abs(steps), 95)
    curvature = np.percentile(np.abs(np.diff(steps)), 95)
    return dict(jump_fs=abs(float(join)), jump_pcm16_lsb=round(abs(join)*32768),
                adjacent_slope_change_fs=float(slope_error),
                interior_step_p95_fs=float(typical), interior_slope_change_p95_fs=float(curvature),
                passed=bool(abs(join) < typical*.10 and slope_error < curvature*.70))


def check(work, clips, definitions, refs, knock_peak, knock_level, ui_level, index, demo):
    files, failures, warnings = {}, [], []
    labels = {"hammer": HAMMERS, "drill": DRILLS, "saw": SAWS, "trowel": TROWELS,
              "mixer": [MIXER], "done": [DONE]}
    for name in [*clips, "AUD-004_all", "AUD-004_site_demo"]:
        path = work/f"{name}.wav"
        entry, valid = inspect_wave(path, name in clips)
        if not valid or entry["clipped_samples"] or entry["peak_dbfs"] > -1:
            failures.append(f"{name}: format, clipping or peak")
        if name in clips:
            entry.update(definitions[name])
            entry["comparable_lufs"] = integrated(path, minimum_window=True)
            low, high = entry["duration_limits_s"]
            if not low <= entry["duration_s"] <= high:
                failures.append(f"{name}: duration")
            if name != MIXER and entry["attack_delay_ms_at_minus40db"] > 5:
                failures.append(f"{name}: attack")
            if abs(entry["comparable_lufs"]-entry["target_comparable_lufs"]) > .75:
                failures.append(f"{name}: loudness target")
            if entry["duration_s"] < .4 and entry["integrated_lufs"] <= -70:
                warnings.append(name+": raw FFmpeg R128 has no full 400 ms window; see comparable_lufs.")
        file_key = ("export/" if name in clips else "review/")+name+".wav"
        files[file_key] = entry
    groups = {}
    for group, names in labels.items():
        rows = [files[f"export/{name}.wav"] for name in names]
        levels = [row["comparable_lufs"] for row in rows]
        peaks = [row["peak_dbfs"] for row in rows]
        if max(levels)-min(levels) > 2 or max(abs(p-np.mean(peaks)) for p in peaks) > 2:
            failures.append(group+": variant level spread")
        if len({row["sha256"] for row in rows}) != len(rows):
            failures.append(group+": identical variants")
        groups[group] = dict(mean_lufs=round(float(np.mean(levels)), 3),
                             loudness_range_lufs=[min(levels), max(levels)],
                             peak_range_dbfs=[min(peaks), max(peaks)],
                             mean_peak_dbfs=round(float(np.mean(peaks)), 3))
    hammer_level = groups["hammer"]["mean_lufs"]
    for group, target in (("hammer", knock_level), ("drill", hammer_level-2),
                          ("saw", hammer_level-2), ("trowel", hammer_level-4),
                          ("mixer", hammer_level-8), ("done", ui_level)):
        if abs(groups[group]["mean_lufs"]-target) > .6:
            failures.append(group+": relative loudness")
    if abs(groups["hammer"]["mean_peak_dbfs"]-knock_peak) > 2:
        failures.append("hammer: peak relative to AUD-003")
    if abs(groups["done"]["mean_peak_dbfs"]+9) > 2:
        failures.append("finished cue: peak relative to AUD-001")

    seam = seam_checks(clips[MIXER])
    if not seam["passed"]:
        failures.append("mixer periodic join")
    raw_reel = read(work/"AUD-004_all.wav")[0]
    for i, row in enumerate(index):
        a = row["start_frame"]
        b = a+row["frames"]
        if not np.array_equal(raw_reel[a:b], clips[Path(row["file"]).stem]):
            failures.append("all-sounds reel: mismatched PCM")
        if i+1 < len(index):
            next_frame = index[i+1]["start_frame"]
            if next_frame-b != SR//2 or np.any(raw_reel[b:next_frame]):
                failures.append("all-sounds reel: non-silent or wrong gap")
    bursts = demo["hammer_bursts_s"]
    intra = np.concatenate([np.diff(burst) for burst in bursts])
    pauses = np.array([b[0]-a[-1] for a, b in zip(bursts, bursts[1:])])
    drill_at = [event["time_s"] for event in demo["events"] if Path(event["file"]).stem in DRILLS]
    drill_intervals = np.diff(drill_at)
    if (any(not 3 <= len(burst) <= 5 for burst in bursts)
            or np.any((intra < .35) | (intra > .60)) or np.any((pauses < 1) | (pauses > 2))
            or np.any((drill_intervals < 4) | (drill_intervals > 7))
            or sum(Path(e["file"]).stem in SAWS for e in demo["events"]) != 1
            or demo["events"][-1]["file"] != DONE+".wav"
            or files["review/AUD-004_site_demo.wav"]["duration_s"] != DEMO_SECONDS):
        failures.append("site demo schedule")
    demo.update(hammer_strike_intervals_s=[round(float(intra.min()), 4), round(float(intra.max()), 4)],
                hammer_pauses_s=[round(float(pauses.min()), 4), round(float(pauses.max()), 4)],
                drill_intervals_s=[round(float(v), 4) for v in drill_intervals])
    return dict(generator="scripts/build_construction_sounds.py", seed=SEED, export_count=len(clips),
                reference_levels=refs, groups=groups, files=files, seam=seam, reel_index=index,
                site_demo=demo, lufs_method="FFmpeg EBU R128 on delivered PCM. Comparable measurements "
                "zero-pad clips shorter than 400 ms to exactly 400 ms for a full measurement window.",
                warnings=warnings, failures=failures, passed=not failures)


def publish(source, destination):
    data = source.read_bytes()
    if destination.exists():
        if destination.read_bytes() != data:
            raise FileExistsError(f"Existing output differs: {destination}")
        return
    with destination.open("xb") as file:
        file.write(data)


def main():
    REVIEW.mkdir(exist_ok=True)
    with TemporaryDirectory(prefix="AUD-004_", dir=REVIEW) as scratch:
        work = Path(scratch)
        clips, definitions, refs, knock_peak, knock_level, ui_level = make_clips(work)
        index = make_reel(work, clips)
        demo = make_demo(work, clips)
        checks = check(work, clips, definitions, refs, knock_peak, knock_level, ui_level, index, demo)
        print(json.dumps({key: checks[key] for key in ("groups", "seam", "export_count", "passed", "failures")},
                         indent=2))
        if not checks["passed"]:
            (REVIEW/"AUD-004_checks.json").write_text(json.dumps(checks, indent=2)+"\n")
            raise SystemExit(1)
        for name in clips:
            publish(work/f"{name}.wav", EXPORT/f"{name}.wav")
        for stem in ("AUD-004_all", "AUD-004_site_demo"):
            publish(work/f"{stem}.wav", REVIEW/f"{stem}.wav")
        (REVIEW/"AUD-004_checks.json").write_text(json.dumps(checks, indent=2)+"\n")


if __name__ == "__main__":
    main()
