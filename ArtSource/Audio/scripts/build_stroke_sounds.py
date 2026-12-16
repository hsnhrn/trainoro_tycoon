#!/usr/bin/env python3
"""Build AUD-006 using NumPy and /usr/bin/ffmpeg. Original synthesis, CC0-1.0."""

from functools import partial
from pathlib import Path
import hashlib
import json

import numpy as np

from audio_common import SR, envelope, finish, insert, lufs, modes, noise, read, times, write

ROOT = Path(__file__).resolve().parents[1]
EXPORT = ROOT / 'export'
REVIEW = ROOT / 'review'
SEED = 418006
PCM_FORMAT = (SR, 1, 2, 'NONE')
BAT_NAMES = [f'ball_bat_{i:02}' for i in range(1, 7)]
TABLE_NAMES = [f'ball_table_{i:02}' for i in range(1, 7)]


def push(t, pitch, speed, texture, band, rng):
    """Rubber cushions the plastic shell, leaving a round, short tock."""
    x = modes(t / speed, np.array([435, 795, 1320, 1985]) * pitch * speed,
              [.012, .006, .004, .002], [.92, .48, .24, .08])
    return x + .21 * texture * band(len(t), 420, 2300 * pitch) * envelope(t, .0032 * speed, .00065)


def loop(t, pitch, speed, texture, band, rng):
    """Grippy rubber drags across the ball and releases into a small shell click."""
    scrape = band(len(t), 1250 * pitch, 4750 * pitch)
    grip = envelope(t, .015 * speed, .003) * (1 + .26 * np.sin(2 * np.pi * 143 * pitch * t))
    x = .67 * texture * scrape * grip
    release = times(.056)
    click = modes(release, np.array([675, 1220, 2280]) * pitch,
                  [.008, .005, .0025], [.58, .38, .16])
    insert(x, click, .0085 * speed)
    return x


def smash(t, pitch, speed, texture, band, rng):
    """Hard rebound with a broad crack and quickly damped blade and shell modes."""
    x = modes(t / speed, np.array([665, 1285, 2490, 3940]) * pitch * speed,
              [.010, .007, .0045, .0025], [.85, .72, .46, .22])
    x += .69 * texture * band(len(t), 1000 * pitch, 7100 * pitch) * envelope(t, .0025 * speed, .00018)
    return x


def block(t, pitch, speed, texture, band, rng):
    """A fixed paddle with a heavily damped blade knock and no friction pass."""
    x = modes(t / speed, np.array([300, 555, 1050]) * pitch * speed,
              [.0062, .0046, .0031], [1, .52, .23])
    return x + .28 * texture * band(len(t), 190, 1480 * pitch) * envelope(t, .0023 * speed, .00045)


def chop(t, pitch, speed, texture, band, rng):
    """A soft contact followed by a textured slice that falls in brightness."""
    x = modes(t, np.array([465, 960, 1810]) * pitch,
              [.009, .0049, .0029], [.69, .34, .17])
    passes = (
        (.003, 2250, 5200, .009, .30),
        (.011, 1380, 3600, .015, .40),
        (.025, 640, 2390, .019, .28),
    )
    for onset, low, high, decay, gain in passes:
        grain = band(len(t), low * pitch, high * pitch)
        swell = envelope(t, decay * speed, .0036)
        insert(x, gain * texture * grain * swell, onset * speed)
    return x


def net(t, pitch, speed, texture, band, rng):
    """Initial mesh thud, then irregular tape and mesh flutter with no room tail."""
    x = modes(t, np.array([173, 319, 540]) * pitch,
              [.017, .011, .005], [.71, .31, .12])
    x += .28 * band(len(t), 110, 1250) * envelope(t, .009 * speed, .0012)
    for index, base in enumerate((.012, .025, .049, .077, .110)):
        onset = base * speed * rng.uniform(.86, 1.14)
        flutter = band(len(t), 380 + 60 * index, (3300 - 300 * index) * pitch)
        grain = flutter * envelope(t, .014 * speed, .0017)
        insert(x, .24 * texture * .78 ** index * grain, onset)
    return x


def edge(t, pitch, speed, texture, band, rng):
    """A short shell tick on a hard wood lip with little low panel resonance."""
    x = modes(t / speed, np.array([970, 1510, 2730, 4320]) * pitch * speed,
              [.008, .007, .0035, .0024], [.48, .79, .37, .16])
    return x + .48 * texture * band(len(t), 1480, 8200 * pitch) * envelope(t, .002 * speed, .00025)


# Handoff order. The last tuple in each family holds the exact variant durations.
FAMILIES = (
    ('hit_push', push, 'bat', -5, (.04, .12), (.067, .076, .058, .085)),
    ('hit_loop', loop, 'bat', -1, (.08, .20), (.113, .132, .102, .148)),
    ('hit_smash', smash, 'bat', 3, (.05, .15), (.059, .071, .054, .081)),
    ('hit_block', block, 'bat', -3, (.03, .10), (.039, .048, .045)),
    ('hit_chop', chop, 'bat', -4, (.08, .20), (.126, .154, .113)),
    ('ball_net', net, 'bat', -6, (.15, .40), (.224, .269, .192)),
    ('ball_edge', edge, 'table', -2, (.03, .10), (.042, .056)),
)


def db(amplitude):
    return float(20 * np.log10(max(amplitude, 1e-12)))


def peak(samples):
    return db(np.max(np.abs(samples)))


def load_reference(name):
    samples, params = read(EXPORT / f'{name}.wav')
    if (params.framerate, params.nchannels, params.sampwidth, params.comptype) != PCM_FORMAT:
        raise ValueError(f'{name}: expected mono 48 kHz PCM16 input')
    return samples


def synthesize(references):
    clips, definitions = {}, {}
    for family_index, (family, voice, reference, offset, limits, durations) in enumerate(FAMILIES):
        for index, duration in enumerate(durations):
            name = f'{family}_{index + 1:02}'
            rng = np.random.default_rng([SEED, family_index, index])
            pitch = (.94, 1.085, .99, .89)[index] * rng.uniform(.98, 1.02)
            speed = duration / durations[0]
            texture = rng.uniform(.87, 1.13)
            dry = voice(times(duration), pitch, speed, texture, partial(noise, rng), rng)
            if family == 'hit_smash':
                # The +3 dB nominal target exceeds the ceiling with these references.
                # This narrow band meets the -1 dBFS ceiling and the +1.5 dB tolerance edge.
                target = -1.04 + (.01, -.02, .02, -.01)[index]
            else:
                target = references[reference] + offset + (-.35, .29, .15, -.09)[index]
            write(EXPORT / f'{name}.wav', finish(dry, target), rng=rng)
            clips[name] = load_reference(name)
            definitions[name] = {'family': family, 'level_reference': reference,
                                 'nominal_difference_db': offset, 'duration_limits_s': limits,
                                 'target_peak_dbfs': round(target, 3), 'pitch_scale': round(pitch, 5)}
    return clips, definitions


def make_reel(clips):
    gap = np.zeros(SR // 2)
    segments, index = [], []
    cursor = 0
    for name, samples in clips.items():
        index.append({'file': f'{name}.wav', 'start_frame': cursor, 'frames': len(samples)})
        segments.extend((samples, gap))
        cursor += len(samples) + len(gap)
    write(REVIEW / 'AUD-006_all.wav', np.concatenate(segments[:-1]))
    return index


def make_demo(clips, rally, ambience):
    room = ambience[:20 * SR]
    if len(room) != 20 * SR:
        raise ValueError('AUD-001 ambience is shorter than 20 seconds')
    table = np.zeros_like(room)
    events = []
    # AUD-001's closest preview table used a 0.50 distance gain.
    distance_gain = .50

    def place(name, at, kind):
        at = round(at, 3)
        samples = clips[name] if name in clips else rally[name]
        insert(table, samples, at, distance_gain)
        events.append({'file': f'{name}.wav', 'time_s': at, 'kind': kind})

    points = (
        (2.0, ('ball_bat_02', 'hit_push_01', 'hit_push_03', 'hit_loop_02',
               'hit_block_01', 'hit_loop_04', 'hit_smash_02'), None),
        (9.5, ('ball_bat_04', 'hit_chop_02', 'hit_loop_01'), 'ball_net_02'),
        (15.0, ('ball_bat_05', 'hit_push_04'), 'ball_edge_02'),
    )
    bounce_index = 0
    for start, contacts, ending in points:
        for index, name in enumerate(contacts):
            at = start + .9 * index
            place(name, at, 'contact')
            if index == len(contacts) - 1 and ending is not None:
                # The net or edge replaces the regular table bounce at the point's end.
                place(ending, at + .35, 'point_end')
            else:
                place(TABLE_NAMES[bounce_index % len(TABLE_NAMES)], at + .35, 'bounce')
                bounce_index += 1
    demo = room + table
    demo[:240] *= np.linspace(0, 1, 240)
    demo[-960:] *= np.linspace(1, 0, 960)
    write(REVIEW / 'AUD-006_rally_demo.wav', demo, rng=np.random.default_rng(SEED + 1))
    return {'table_distance_m': 3, 'table_gain_db': round(db(distance_gain), 3),
            'ambience_source': 'export/amb_hall_loop.wav', 'ambience_gain_db': 0,
            'component_peak_dbfs': {'table': round(peak(table), 3), 'ambience': round(peak(room), 3)},
            'events': events}


def inspect(path):
    samples, params = read(path)
    entry = {
        'duration_s': len(samples) / params.framerate, 'sample_rate': params.framerate,
        'channels': params.nchannels, 'bits': params.sampwidth * 8, 'frames': len(samples),
        'peak_dbfs': round(peak(samples), 3), 'integrated_lufs': lufs(path),
        'clipped_samples': int(np.count_nonzero(np.abs(samples) >= 32767 / 32768)),
        'bytes': path.stat().st_size, 'sha256': hashlib.sha256(path.read_bytes()).hexdigest(),
    }
    valid_format = (params.framerate, params.nchannels, params.sampwidth, params.comptype) == PCM_FORMAT
    return samples, entry, valid_format


def transient_metrics(samples):
    magnitude = np.abs(samples)
    attack_frame = np.flatnonzero(magnitude >= .01 * max(magnitude))[0]
    power = np.abs(np.fft.rfft(samples)) ** 2
    frequencies = np.fft.rfftfreq(len(samples), 1 / SR)
    energy = np.cumsum(samples ** 2)
    return {
        'attack_delay_ms_at_minus40db': round(float(1000 * attack_frame / SR), 3),
        'power_weighted_centroid_hz': round(float(np.dot(power, frequencies) / sum(power)), 1),
        'energy_90pct_ms': round(float(1000 * np.searchsorted(energy, .9 * energy[-1]) / SR), 2),
    }


def check_delivery(definitions, reference_peaks, references, index, demo):
    files, failures, families = {}, [], {}
    directories = {
        EXPORT: [f'{name}.wav' for name in definitions],
        REVIEW: ['AUD-006_all.wav', 'AUD-006_rally_demo.wav'],
    }
    for directory, names in directories.items():
        for name in names:
            path = directory / name
            key = path.relative_to(ROOT).as_posix()
            samples, entry, valid_format = inspect(path)
            files[key] = entry
            if not valid_format or entry['clipped_samples'] or entry['peak_dbfs'] > -1:
                failures.append(f'{key}: format, clipping or peak ceiling')
            if directory == EXPORT:
                definition = definitions[path.stem]
                entry.update(definition)
                entry.update(transient_metrics(samples))
                entry['peak_difference_to_ball_bat_average_db'] = round(entry['peak_dbfs'] - references['bat'], 3)
                ref_difference = round(entry['peak_dbfs'] - references[definition['level_reference']], 3)
                entry['peak_difference_to_level_reference_db'] = ref_difference
                low, high = definition['duration_limits_s']
                if not low <= entry['duration_s'] <= high or entry['attack_delay_ms_at_minus40db'] > 5:
                    failures.append(f'{key}: duration or attack')
                if abs(ref_difference - definition['nominal_difference_db']) > 1.5:
                    failures.append(f'{key}: relative level outside 1.5 dB tolerance')

    for family, _, _, _, _, durations in FAMILIES:
        entries = [item for item in files.values() if item.get('family') == family]
        peaks = [entry['peak_dbfs'] for entry in entries]
        spread = round(max(peaks) - min(peaks), 3)
        unique = len({entry['sha256'] for entry in entries})
        families[family] = {'variants': len(entries), 'peak_spread_db': spread, 'unique_wavs': unique}
        if spread > 2 or unique != len(durations):
            failures.append(f'{family}: peak spread or variant count')

    if files['review/AUD-006_rally_demo.wav']['duration_s'] != 20:
        failures.append('Demo is not 20 s')
    expected_frames = index[-1]['start_frame'] + index[-1]['frames']
    if files['review/AUD-006_all.wav']['frames'] != expected_frames:
        failures.append('Reel length does not match the clip timings')
    return {
        'generator': 'scripts/build_stroke_sounds.py', 'seed': SEED,
        'level_method': 'Peak dBFS relative to the arithmetic mean of the six AUD-001 peaks in dBFS',
        'lufs_method': 'ffmpeg ebur128=peak=true on delivered WAV without padding',
        'aud001_reference_peaks_dbfs': reference_peaks,
        'aud001_mean_peaks_dbfs': {key: round(value, 3) for key, value in references.items()},
        'files': files, 'families': families, 'all_reel_index': index, 'rally_demo': demo,
        'export_count': len(definitions), 'failures': failures, 'passed': not failures,
        'notes': [
            'FFmpeg reports -70 LUFS for the unpadded exports. Their durations are below the 400 ms integration window.',
            'The bat mean and +3 dB nominal smash target imply +0.4 dBFS. The smash peaks use the overlap between the -1 dBFS ceiling and the target tolerance.',
        ],
    }


def main():
    rally = {name: load_reference(name) for name in BAT_NAMES + TABLE_NAMES}
    ambience = load_reference('amb_hall_loop')
    reference_peaks = {kind: {name: round(peak(rally[name]), 5) for name in names}
                       for kind, names in (('bat', BAT_NAMES), ('table', TABLE_NAMES))}
    references = {kind: float(np.mean(list(peaks.values()))) for kind, peaks in reference_peaks.items()}
    REVIEW.mkdir(exist_ok=True)
    clips, definitions = synthesize(references)
    index = make_reel(clips)
    demo = make_demo(clips, rally, ambience)
    checks = check_delivery(definitions, reference_peaks, references, index, demo)
    (REVIEW / 'AUD-006_checks.json').write_text(json.dumps(checks, indent=2) + '\n')
    print(json.dumps({key: checks[key] for key in ('export_count', 'passed', 'failures')}, indent=2))
    if checks['failures']:
        raise SystemExit(1)


if __name__ == '__main__':
    main()
