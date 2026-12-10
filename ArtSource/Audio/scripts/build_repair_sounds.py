#!/usr/bin/env python3
"""Build AUD-003 with NumPy and /usr/bin/ffmpeg. Original synthesis, CC0-1.0."""

from functools import partial
from pathlib import Path
import hashlib
import json

import numpy as np

from audio_common import SR, envelope, finish, insert, lufs, modes, read, times, write
from audio_common import noise as shaped_noise

ROOT = Path(__file__).resolve().parents[1]
EXPORT = ROOT / 'export'
REVIEW = ROOT / 'review'
SEED = 418003
RATCHETS = [f'tool_ratchet_{i:02}' for i in range(1, 7)]
KNOCKS = [f'tool_knock_{i:02}' for i in range(1, 5)]
BATS = [f'ball_bat_{i:02}' for i in range(1, 7)]
TABLES = [f'ball_table_{i:02}' for i in range(1, 7)]
DEMO_SECONDS = 20
RALLY_GAIN_DB = -8
PCM_FORMAT = (SR, 1, 2, 'NONE')


def pawl(noise, pitch, loaded=False):
    """A tooth snaps past the pawl, then the pawl strikes its seat."""
    t = times(.039)
    x = modes(t, np.array([930, 1760, 2910, 4210]) * pitch,
              [.009, .0045, .0028, .0015], [.38, .32, .21, .08])
    x += .43 * noise(len(t), 860, 4950) * envelope(t, .0019, .00022)
    seat = times(.031)
    contact = modes(seat, np.array([560, 1180, 2180]) * pitch,
                    [.009, .005, .0027], [.38, .32, .17])
    if loaded:
        # The bolt and socket take up the play at the end of a tightening stroke.
        contact += modes(seat, [318, 690], [.012, .008], [.7, .31])
        x *= .65
    insert(x, contact, .0036 if loaded else .0018)
    return x


def ratchet(rng, noise, count, space, pitch, duration, bite):
    t = times(duration)
    gaps = space * np.linspace(1.13, .86, count - 1) * rng.uniform(.92, 1.08, count - 1)
    onsets = np.r_[0, np.cumsum(gaps)]
    x = .018 * noise(len(t), 180, 1300) * envelope(t, duration / 3, .003)
    for i, onset in enumerate(onsets):
        loaded = bite and i == count - 1
        tooth_pitch = pitch * rng.uniform(.93, 1.07) * (.79 if loaded else 1)
        gain = rng.uniform(.54, .85) * (1.32 if loaded else 1)
        insert(x, pawl(noise, tooth_pitch, loaded), onset, gain)
    details = {'tooth_count': count, 'tooth_onsets_s': onsets.round(5).tolist(),
               'pitch_scale': pitch, 'final_bite': bite}
    return x, details


def knock(noise, steel, pitch, duration):
    t = times(duration)
    if steel:
        x = modes(t, np.array([280, 671, 1240, 2130]) * pitch,
                  [.020, .013, .007, .004], [.76, .68, .28, .12])
        x += .34 * noise(len(t), 410, 3550) * envelope(t, .0036, .00045)
    else:
        x = modes(t, np.array([152, 306, 587, 1040]) * pitch,
                  [.015, .011, .007, .004], [1, .48, .21, .10])
        x += .42 * noise(len(t), 105, 1660) * envelope(t, .005, .00085)
    return x


def toolbox(rng, noise, down):
    t = times(.46 if down else .36)
    # Down starts with the rubber-footed case against the floor. Up starts at the hinge.
    if down:
        x = modes(t, [83, 169, 362, 704], [.033, .023, .017, .011], [1, .54, .34, .15])
        x += .40 * noise(len(t), 65, 1200) * envelope(t, .012, .0013)
        onsets = [.022, .051, .069, .103, .144, .190, .239, .302]
    else:
        x = modes(t, [380, 873, 1670, 2770], [.013, .010, .005, .003], [.53, .58, .36, .12])
        x += .37 * noise(len(t), 730, 3900) * envelope(t, .0036, .00034)
        lift = times(.19)
        insert(x, .12 * noise(len(lift), 100, 1100) * envelope(lift, .041, .005), .024)
        onsets = [.034, .065, .087, .122, .172, .223]
    for i, onset in enumerate(onsets):
        local = times(.069)
        pitch = rng.uniform(.78, 1.22)
        strike = modes(local, np.array([450, 1060, 1980, 3360]) * pitch,
                       [.019, .011, .006, .0029], [.33, .54, .28, .11])
        strike += .33 * noise(len(local), 540, 4010) * envelope(local, .0034)
        gain = (.53 if down else .50) * .79 ** i * rng.uniform(.68, 1.18)
        insert(x, strike, onset, gain)
    return x, {'rattle_onsets_s': onsets}


def db(amplitude):
    return float(20 * np.log10(max(amplitude, 1e-12)))


def peak(x):
    return db(np.max(np.abs(x)))


def format_matches(params):
    return (params.framerate, params.nchannels, params.sampwidth, params.comptype) == PCM_FORMAT


def load_export(name):
    x, params = read(EXPORT / f'{name}.wav')
    if not format_matches(params):
        raise ValueError(f'{name}: expected mono 48 kHz PCM16 input')
    return x


def synthesize(bat_peak):
    rng = np.random.default_rng(SEED)
    noise = partial(shaped_noise, rng)
    dither_rng = np.random.default_rng(SEED + 1)
    clips, definitions = {}, {}

    def add(name, x, target, limits, design):
        path = EXPORT / f'{name}.wav'
        write(path, finish(x, target), rng=dither_rng)
        clips[name] = load_export(name)
        definitions[name] = {'target_peak_dbfs': round(target, 3),
                             'duration_limits_s': limits, **design}

    strokes = [
        # Tooth count, nominal spacing, pitch scale, duration, final bite.
        (3, .069, .92, .222, False),
        (5, .051, 1.09, .288, True),
        (6, .050, 1.01, .338, False),
        (4, .090, .85, .371, True),
        (7, .058, 1.14, .439, False),
        (8, .059, .97, .505, True),
    ]
    for name, stroke, level in zip(RATCHETS, strokes, [-.6, .2, -.15, .55, -.3, .3]):
        x, design = ratchet(rng, noise, *stroke)
        add(name, x, bat_peak - 3 + level, [.2, .6], design)
    taps = [(True, .95, .129), (True, 1.11, .143), (False, 1.10, .117), (False, .85, .158)]
    for name, (steel, pitch, duration), level in zip(KNOCKS, taps, [.45, -.25, -.45, .25]):
        add(name, knock(noise, steel, pitch, duration), bat_peak - 3 + level, [.08, .3],
            {'material': 'steel' if steel else 'wood', 'pitch_scale': pitch})
    for name, down, level, limits in [
        ('toolbox_down', True, .2, [.3, .8]), ('toolbox_up', False, -.2, [.2, .6])
    ]:
        x, design = toolbox(rng, noise, down)
        add(name, x, bat_peak - 5 + level, limits, design)
    return clips, definitions


def make_reel(clips):
    gap = np.zeros(SR // 2)
    segments, index = [], []
    cursor = 0
    for name, x in clips.items():
        index.append({'file': f'{name}.wav', 'start_frame': cursor, 'frames': len(x)})
        segments.extend([x, gap])
        cursor += len(x) + len(gap)
    write(REVIEW / 'AUD-003_all.wav', np.concatenate(segments[:-1]))
    return index


def make_demo(clips, rally, ambience):
    rng = np.random.default_rng(SEED + 2)
    length = DEMO_SECONDS * SR
    repair_bus, rally_bus = np.zeros(length), np.zeros(length)
    repair_events, rally_events = [], []

    def place(bus, samples, events, name, at, gain_db):
        at = round(at * SR) / SR
        insert(bus, samples[name], at, 10 ** (gain_db / 20))
        events.append({'clip': name, 'time_s': at, 'gain_db': gain_db})

    place(repair_bus, clips, repair_events, 'toolbox_down', .12, 0)
    # Complete an eight-second work window. Every fourth stroke is a knock.
    last = {}
    at = 1.0
    stroke = 0
    while at <= 9 - max(len(clips[name]) for name in RATCHETS) / SR:
        group = KNOCKS if stroke % 4 == 1 else RATCHETS
        group_name = group[0]
        name = rng.choice([name for name in group if name != last.get(group_name)])
        last[group_name] = name
        place(repair_bus, clips, repair_events, name, at, 0)
        at += rng.uniform(.55, 1.1)
        stroke += 1
    place(repair_bus, clips, repair_events, 'toolbox_up', 9.0, 0)

    at = .24
    while at < DEMO_SECONDS - .8:
        interval = rng.uniform(.73, .86)
        place(rally_bus, rally, rally_events, rng.choice(BATS), at, RALLY_GAIN_DB)
        place(rally_bus, rally, rally_events, rng.choice(TABLES), at + .7 * interval, RALLY_GAIN_DB)
        at += interval

    room = ambience[:length]
    if len(room) != length:
        raise ValueError('AUD-001 ambience is shorter than the review demo')
    demo = room + repair_bus + rally_bus
    demo[:240] *= np.linspace(0, 1, 240)
    demo[-960:] *= np.linspace(1, 0, 960)
    write(REVIEW / 'AUD-003_repair_demo.wav', demo, rng=np.random.default_rng(SEED + 3))
    return {'repair_window_s': [1, 9], 'repair_distance_m': [2, 3],
            'rally_distance_m': 6, 'rally_events': rally_events, 'repair_events': repair_events,
            'ambience_source': 'export/amb_hall_loop.wav', 'ambience_gain_db': 0,
            'component_peak_dbfs': {name: round(peak(x), 3) for name, x in
                                    [('repair', repair_bus), ('rally', rally_bus), ('ambience', room)]},
            'listened': False}


def inspect_wave(path, is_export):
    x, params = read(path)
    entry = {
        'duration_s': params.nframes / params.framerate, 'sample_rate': params.framerate,
        'channels': params.nchannels, 'bits': params.sampwidth * 8, 'frames': params.nframes,
        'peak_dbfs': round(peak(x), 3), 'integrated_lufs': lufs(path),
        'rms_dbfs': round(db(np.sqrt(np.mean(x ** 2))), 3),
        'clipped_samples': int(np.count_nonzero(np.abs(x) >= 32767 / 32768)),
        'bytes': path.stat().st_size, 'sha256': hashlib.sha256(path.read_bytes()).hexdigest(),
    }
    if is_export:
        magnitude = np.abs(x)
        attack = np.flatnonzero(magnitude >= .01 * max(magnitude))[0]
        entry['attack_delay_ms_at_minus40db'] = round(float(attack / SR * 1000), 3)
        power = np.abs(np.fft.rfft(x)) ** 2
        high = np.fft.rfftfreq(len(x), 1 / SR) >= 6000
        entry['energy_above_6khz_pct'] = round(float(100 * sum(power[high]) / sum(power)), 4)
    return entry, format_matches(params)


def check_delivery(definitions, bat_levels, reel_index, demo):
    files, warnings, failures = {}, [], []
    summaries = {}
    paths = [EXPORT / f'{name}.wav' for name in definitions]
    paths.extend(REVIEW / filename for filename in ('AUD-003_all.wav', 'AUD-003_repair_demo.wav'))
    for path in paths:
        key = str(path.relative_to(ROOT))
        is_export = path.parent == EXPORT
        entry, valid_format = inspect_wave(path, is_export)
        files[key] = entry
        if not valid_format or entry['clipped_samples'] or entry['peak_dbfs'] > -1:
            failures.append(f'{key}: format, clipping or peak ceiling')
        if is_export:
            entry.update(definitions[path.stem])
            low, high = entry['duration_limits_s']
            if not low <= entry['duration_s'] <= high or entry['attack_delay_ms_at_minus40db'] > 5:
                failures.append(f'{key}: duration or attack')
            if entry['duration_s'] < .4 and entry['integrated_lufs'] <= -70:
                warnings.append(f'{key}: EBU R128 returned -70 LUFS below its 400 ms window')

    for group, names in [('ratchet', RATCHETS), ('knock', KNOCKS),
                         ('toolbox', ['toolbox_down', 'toolbox_up'])]:
        entries = [files[f'export/{name}.wav'] for name in names]
        levels = [item['peak_dbfs'] for item in entries]
        mean = float(np.mean(levels))
        unique = len({item['sha256'] for item in entries})
        summaries[group] = {'mean_peak_dbfs': round(mean, 3), 'unique_files': unique,
                            'peak_spread_db': round(max(levels) - min(levels), 3)}
        target = float(np.mean(list(bat_levels.values()))) - 3
        if group == 'toolbox':
            target = summaries['ratchet']['mean_peak_dbfs'] - 2
        if max(abs(level - mean) for level in levels) > 2 or abs(mean - target) > .5 or unique != len(names):
            failures.append(f'{group}: variant spread, relative level or duplicate PCM')

    strokes = [e['time_s'] for e in demo['repair_events'] if e['clip'] in RATCHETS + KNOCKS]
    gaps = np.diff(strokes)
    demo['tool_interval_range_s'] = [round(float(min(gaps)), 5), round(float(max(gaps)), 5)]
    if not np.all((.55 <= gaps) & (gaps <= 1.1)):
        failures.append('Demo tool interval out of bounds')
    if files['review/AUD-003_repair_demo.wav']['duration_s'] != DEMO_SECONDS:
        failures.append('Wrong demo duration')
    return {
        'generator': 'scripts/build_repair_sounds.py', 'seed': SEED,
        'lufs_method': 'ffmpeg ebur128=peak=true on delivered WAV, unpadded',
        'aud001_bat_peak_dbfs': bat_levels, 'files': files, 'variant_groups': summaries,
        'all_reel_index': reel_index, 'repair_demo': demo, 'export_count': len(definitions),
        'warnings': warnings, 'failures': failures, 'passed': not failures,
    }


def main():
    rally = {name: load_export(name) for name in BATS + TABLES}
    ambience = load_export('amb_hall_loop')
    bat_levels = {name: round(peak(rally[name]), 3) for name in BATS}
    REVIEW.mkdir(exist_ok=True)
    clips, definitions = synthesize(float(np.mean(list(bat_levels.values()))))
    index = make_reel(clips)
    demo = make_demo(clips, rally, ambience)
    checks = check_delivery(definitions, bat_levels, index, demo)
    (REVIEW / 'AUD-003_checks.json').write_text(json.dumps(checks, indent=2) + '\n')
    print(json.dumps({key: checks[key] for key in ('export_count', 'passed', 'warnings', 'failures')}, indent=2))
    if checks['failures']:
        raise SystemExit(1)


if __name__ == '__main__':
    main()
