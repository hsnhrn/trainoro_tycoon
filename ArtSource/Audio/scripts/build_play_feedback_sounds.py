#!/usr/bin/env python3
"""Build and verify AUD-007 play feedback. Original synthesis, CC0-1.0."""

from dataclasses import dataclass
import hashlib
import json
from pathlib import Path
import sys

import numpy as np

sys.dont_write_bytecode = True
from audio_common import SR, envelope, finish, insert, lufs, noise, read, times, write
from build_room_sounds import handclap

ROOT = Path(__file__).resolve().parents[1]
EXPORT = ROOT / 'export'
REVIEW = ROOT / 'review'
SEED = 418007
CONFIRM = 'ui_confirm'
CLAP_REFERENCES = tuple(f'crowd_applause_{i:02}' for i in range(1, 4))
BAT_REFERENCES = tuple(f'ball_bat_{i:02}' for i in range(1, 7))


@dataclass(frozen=True)
class Cue:
    name: str
    family: str
    duration: float
    bounds: tuple
    delta: float
    adjustment: float = 0
    notes: tuple = ()  # Onset in seconds, MIDI note, amplitude, decay in seconds.
    brightness: float = 0
    people: int = 0


CUES = (
    Cue('play_perfect_01', 'perfect', .288, (.2, .35), 0, -.2,
        ((0, 79, .86, .032), (.078, 86, 1, .049)), .82),
    Cue('play_perfect_02', 'perfect', .304, (.2, .35), 0, .2,
        ((0, 77, .85, .034), (.086, 84, 1, .052)), .72),
    Cue('play_good_01', 'good', .183, (.12, .25), -4, -.16,
        ((0, 64, 1, .039),), .24),
    Cue('play_good_02', 'good', .194, (.12, .25), -4, .16,
        ((0, 67, 1, .044),), .19),
    Cue('play_miss_01', 'miss', .280, (.2, .35), -4, .18,
        ((0, 60, 1, .034), (.108, 57, .81, .039)), .045),
    Cue('play_miss_02', 'miss', .298, (.2, .35), -4, -.18,
        ((0, 62, 1, .037), (.116, 59, .78, .043)), .055),
    Cue('play_point_you', 'point_you', .588, (.4, .7), 1,
        notes=((0, 76, .77, .051), (.115, 79, .85, .057), (.239, 84, 1, .080)),
        brightness=.60),
    Cue('play_point_them', 'point_them', .427, (.3, .5), -3,
        notes=((0, 65, .88, .056), (.148, 60, 1, .067)), brightness=.30),
    Cue('play_ring_tick', 'ring_tick', .041, (.02, .06), -10),
    Cue('watch_clap_01', 'clap', 1.032, (.8, 1.6), -6, -.2, people=3),
    Cue('watch_clap_02', 'clap', 1.256, (.8, 1.6), -6, .2, people=4),
    Cue('watch_clap_03', 'clap', 1.482, (.8, 1.6), -6, people=6),
)

# Seconds, export name, gain in dB. Flicks use regular AUD-001 bat contact.
DEMO_EVENTS = (
    (1.050, 'ball_bat_02', -4), (1.180, 'ball_table_01', -6),
    (1.365, 'ball_table_03', -6), (1.640, 'play_ring_tick', -6),
    (1.658, 'hit_push_01', -4), (1.708, 'play_good_01', -8),
    (1.960, 'ball_table_04', -6), (2.205, 'hit_loop_02', -4),
    (2.472, 'ball_table_02', -6), (2.693, 'play_ring_tick', -6),
    (2.711, 'hit_block_01', -4), (2.761, 'play_perfect_01', -8),
    (3.030, 'ball_table_05', -6), (3.286, 'hit_push_03', -4),
    (3.535, 'ball_net_02', -5), (3.700, 'play_point_you', -8),
    (4.265, 'watch_clap_02', -2),
    (7.450, 'ball_bat_03', -4), (7.580, 'ball_table_06', -6),
    (7.785, 'ball_table_02', -6), (8.055, 'hit_push_02', -4),
    (8.360, 'ball_table_04', -6), (8.630, 'hit_loop_01', -4),
    (8.680, 'play_miss_02', -8), (9.025, 'ball_floor_02', -6),
    (9.280, 'play_point_them', -8),
    (13.500, 'ball_bat_04', -4), (13.640, 'ball_table_01', -6),
    (13.840, 'ball_table_05', -6), (14.085, 'ball_bat_06', -4),
    (14.135, 'play_perfect_02', -8), (14.410, 'ball_table_03', -6),
    (14.925, 'ball_floor_01', -6), (15.080, 'play_point_you', -8),
)


def gain(db):
    return 10 ** (db / 20)


def db(amplitude):
    return float(20 * np.log10(max(amplitude, 1e-12)))


def peak(samples):
    return db(np.max(np.abs(samples)))


def note_hz(midi_note):
    return 440 * 2 ** ((midi_note - 69) / 12)


def mallet(cue, rng):
    """Fixed-pitch modes with a fast mallet transient and damped upper partials."""
    samples = np.zeros(round(cue.duration * SR))
    for onset, midi_note, loudness, decay in cue.notes:
        t = times(cue.duration - onset)
        pitch = note_hz(midi_note)
        phase = 2 * np.pi * pitch * t
        tone = np.sin(phase) * envelope(t, decay, .0024)
        tone += .27 * cue.brightness * np.sin(2 * phase) * envelope(t, decay * .58, .0011)
        tone += .20 * cue.brightness * np.sin(2.76 * phase) * envelope(t, decay * .29, .0009)
        tone += .09 * cue.brightness * np.sin(4.08 * phase) * envelope(t, decay * .16, .0005)
        tap = noise(rng, len(t), 540, 2700) * envelope(t, .002, .0007)
        insert(samples, loudness * (tone + (.016 + .022 * cue.brightness) * tap), onset)
    return samples


def wood_tick(duration, rng):
    t = times(duration)
    body = .82 * np.sin(2 * np.pi * 1472 * t) * envelope(t, .0036, .00052)
    shell = .23 * np.sin(2 * np.pi * 2530 * t) * envelope(t, .0016, .0004)
    tap = .22 * noise(rng, len(t), 920, 3420) * envelope(t, .0015, .00036)
    return body + shell + tap


def small_applause(cue, rng):
    """Individual hands from AUD-005's clap model with staggered starts and stops."""
    samples = np.zeros(round(cue.duration * SR))
    clappers = []
    for person in range(cue.people):
        at = 0 if person == 0 else rng.uniform(.040, .235)
        stop = cue.duration - rng.uniform(.11, .26)
        interval = rng.uniform(.178, .291)
        tone = rng.uniform(.80, 1.13)
        loudness = rng.uniform(.62, .99)
        onsets = []
        if person == 0:
            last = cue.duration - .068
            beats = round(last / interval)
            schedule = np.linspace(0, last, beats + 1)
            schedule[1:-1] += rng.uniform(-.021, .021, size=beats - 1)
        else:
            schedule = []
            while at < stop:
                schedule.append(at)
                at += interval * rng.uniform(.82, 1.18)
        for at in schedule:
            burst = handclap(rng, .050, tone * rng.uniform(.94, 1.06), rng.uniform(.84, 1.02))
            fade = 1 - .62 * np.clip((at / cue.duration - .30) / .70, 0, 1)
            insert(samples, burst, at, loudness * fade * rng.uniform(.78, 1.12))
            onsets.append(round(at, 5))
        clappers.append(onsets)
    # Round off coincident transients before peak matching to the crowd reference.
    drive = {3: .64, 4: .49, 6: .37}[cue.people]
    return np.tanh(drive * samples), clappers


def inspect(path):
    samples, params = read(path)
    measured_lufs = lufs(path) if len(samples) >= .4 * SR else None
    return samples, {
        'duration_s': len(samples) / params.framerate,
        'frames': len(samples),
        'sample_rate': params.framerate,
        'channels': params.nchannels,
        'bits': 8 * params.sampwidth,
        'compression': params.comptype,
        'peak_dbfs': round(peak(samples), 3),
        'integrated_lufs': measured_lufs,
        'clipped_samples': int(np.count_nonzero(np.abs(samples) >= 32767 / 32768)),
        'bytes': path.stat().st_size,
        'sha256': hashlib.sha256(path.read_bytes()).hexdigest(),
    }


def spectrum(samples):
    frequencies = np.fft.rfftfreq(len(samples), 1 / SR)
    energy = np.abs(np.fft.rfft(samples)) ** 2
    return frequencies, energy


def band_percentage(frequencies, energy, low, high):
    band = (frequencies >= low) & (frequencies < high)
    return round(float(100 * energy[band].sum() / energy.sum()), 2)


def dominant_note(samples):
    # A 1 Hz zero-padded grid, with interpolation around the largest spectral peak.
    power = np.abs(np.fft.rfft(samples * np.hanning(len(samples)), n=SR)) ** 2
    index = np.argmax(power)
    left, middle, right = np.log(np.maximum(power[index - 1:index + 2], 1e-30))
    return float(index + .5 * (left - right) / (left - 2 * middle + right))


def note_checks(samples, cue):
    events = []
    for onset, expected, _, _ in cue.notes:
        offset = round(onset * SR)
        # The first 60 ms belongs to this note for all phrases.
        frequency = dominant_note(samples[offset:offset + round(.060 * SR)])
        measured = round(69 + 12 * np.log2(frequency / 440))
        cents = 1200 * np.log2(frequency / note_hz(expected))
        events.append({'onset_s': onset, 'expected_midi': expected, 'measured_midi': measured,
                       'expected_hz': round(note_hz(expected), 2), 'measured_hz': round(frequency, 2),
                       'error_cents': round(float(cents), 2),
                       'in_c_major': measured % 12 in (0, 2, 4, 5, 7, 9, 11)})
    return events


def make_reel(clips):
    segments, index = [], []
    cursor = 0
    for name, samples in clips.items():
        index.append({'name': name, 'start_frame': cursor, 'frames': len(samples)})
        segments.extend((samples, np.zeros(SR // 2)))
        cursor += len(samples) + SR // 2
    write(REVIEW / 'AUD-007_all.wav', np.concatenate(segments[:-1]))
    return index


def make_demo(clips):
    ambience, _ = read(EXPORT / 'amb_hall_loop.wav')
    room = ambience[:20 * SR] * gain(-3)
    room[:480] *= np.linspace(0, 1, 480)
    room[-4800:] *= np.linspace(1, 0, 4800)
    ball = np.zeros_like(room)
    feedback = np.zeros_like(room)
    events = []
    for at, name, level in DEMO_EVENTS:
        is_feedback = name in clips
        samples = clips[name] if is_feedback else read(EXPORT / f'{name}.wav')[0]
        insert(feedback if is_feedback else ball, samples, at, gain(level))
        events.append({'time_s': at, 'file': f'export/{name}.wav',
                       'gain_db': level, 'placed_peak_dbfs': round(peak(samples) + level, 3)})
    pairs = []
    for contact, cue in zip(events, events[1:]):
        if not cue['file'].startswith(('export/play_good', 'export/play_perfect', 'export/play_miss')):
            continue
        lead = round(cue['time_s'] - contact['time_s'], 3)
        difference = round(cue['placed_peak_dbfs'] - contact['placed_peak_dbfs'], 3)
        pairs.append({'contact': contact['file'], 'cue': cue['file'], 'cue_delay_s': lead,
                      'cue_minus_contact_peak_db': difference})
    write(REVIEW / 'AUD-007_game_demo.wav', room + ball + feedback,
          rng=np.random.default_rng([SEED, 99]))
    return {
        'ambience_source': 'export/amb_hall_loop.wav', 'ambience_gain_db': -3,
        'component_peaks_dbfs': {key: round(peak(value), 3) for key, value in
                                  (('ambience', room), ('ball', ball), ('feedback', feedback))},
        'contact_and_feedback': pairs, 'events': events,
    }


def main():
    REVIEW.mkdir(exist_ok=True)
    reference_names = (CONFIRM, 'ui_error', 'ui_goal', *CLAP_REFERENCES, *BAT_REFERENCES)
    references = {}
    for name in reference_names:
        samples, entry = inspect(EXPORT / f'{name}.wav')
        if name in BAT_REFERENCES:
            frequencies, energy = spectrum(samples)
            entry['energy_pct_450_to_600_hz'] = band_percentage(frequencies, energy, 450, 600)
        references[name] = entry
    confirm_peak = references[CONFIRM]['peak_dbfs']
    clap_peak = float(np.mean([references[name]['peak_dbfs'] for name in CLAP_REFERENCES]))

    clips, files, groups, failures = {}, {}, {}, []
    for index, cue in enumerate(CUES):
        rng = np.random.default_rng([SEED, index])
        clappers = []
        if cue.people:
            raw, clappers = small_applause(cue, rng)
        elif cue.notes:
            raw = mallet(cue, rng)
        else:
            raw = wood_tick(cue.duration, rng)
        reference = clap_peak if cue.people else confirm_peak
        path = EXPORT / f'{cue.name}.wav'
        write(path, finish(raw, reference + cue.delta + cue.adjustment), rng=rng)
        samples, entry = inspect(path)
        clips[cue.name] = samples
        files[path.relative_to(ROOT).as_posix()] = entry
        groups.setdefault(cue.family, []).append(entry)
        frequencies, energy = spectrum(samples)
        attack = np.flatnonzero(abs(samples) >= .01 * max(abs(samples)))[0] * 1000 / SR
        notes = note_checks(samples, cue)
        entry.update(
            attack_ms_at_minus40db=round(float(attack), 3),
            peak_difference_to_ui_confirm_db=round(entry['peak_dbfs'] - confirm_peak, 3),
            level_reference='mean AUD-005 crowd applause peak dBFS' if cue.people else CONFIRM,
            nominal_level_difference_db=cue.delta,
            peak_difference_to_level_reference_db=round(entry['peak_dbfs'] - reference, 3),
            energy_pct_below_200_hz=band_percentage(frequencies, energy, 0, 200),
            energy_pct_450_to_600_hz=band_percentage(frequencies, energy, 450, 600),
            notes=notes,
        )
        if clappers:
            entry['clap_onsets_s_by_person'] = clappers
        if not cue.bounds[0] <= entry['duration_s'] <= cue.bounds[1] or attack > 5:
            failures.append(f'{cue.name}: duration or attack')
        if abs(entry['peak_difference_to_level_reference_db'] - cue.delta) > 1.5:
            failures.append(f'{cue.name}: relative peak level')
        if any(not event['in_c_major'] or abs(event['error_cents']) > 15 for event in notes):
            failures.append(f'{cue.name}: measured pitch')
        if entry['energy_pct_below_200_hz'] > 5:
            failures.append(f'{cue.name}: excessive energy below 200 Hz')

    variant_spreads = {}
    for family, entries in groups.items():
        peaks = [entry['peak_dbfs'] for entry in entries]
        spread = round(max(peaks) - min(peaks), 3)
        variant_spreads[family] = spread
        if spread > 2 or len({entry['sha256'] for entry in entries}) != len(entries):
            failures.append(f'{family}: variant spread or duplicate audio')

    reel_index = make_reel(clips)
    demo = make_demo(clips)
    reel_samples, reel_entry = inspect(REVIEW / 'AUD-007_all.wav')
    _, demo_entry = inspect(REVIEW / 'AUD-007_game_demo.wav')
    files['review/AUD-007_all.wav'] = reel_entry
    files['review/AUD-007_game_demo.wav'] = demo_entry
    for key, entry in files.items():
        pcm = (entry['sample_rate'], entry['channels'], entry['bits'], entry['compression'])
        if pcm != (SR, 1, 16, 'NONE') or entry['clipped_samples'] or entry['peak_dbfs'] > -1:
            failures.append(f'{key}: PCM format, sample clipping or peak ceiling')
        entry['peak_difference_to_ui_confirm_db'] = round(entry['peak_dbfs'] - confirm_peak, 3)

    cursor = 0
    for index, event in enumerate(reel_index):
        end = cursor + event['frames']
        if not np.array_equal(reel_samples[cursor:end], clips[event['name']]):
            failures.append(f"Reel: sample mismatch for {event['name']}")
        cursor = end
        if index < len(reel_index) - 1:
            if np.any(reel_samples[cursor:cursor + SR // 2]):
                failures.append(f"Reel: non-silent gap after {event['name']}")
            cursor += SR // 2
    if len(reel_samples) != cursor:
        failures.append('Reel: incorrect total duration')
    if demo_entry['frames'] != 20 * SR:
        failures.append('Game demo: incorrect total duration')
    for pair in demo['contact_and_feedback']:
        if pair['cue_delay_s'] != .05 or pair['cue_minus_contact_peak_db'] >= 0:
            failures.append(f"Game demo: contact timing or level for {pair['cue']}")

    checks = {
        'generator': 'scripts/build_play_feedback_sounds.py',
        'seed': SEED,
        'export_count': len(clips),
        'level_method': 'Peak dBFS relative to ui_confirm or the mean AUD-005 applause peak in dBFS',
        'lufs_method': 'Unpadded ffmpeg ebur128, null below the 400 ms integration window',
        'key': 'C major',
        'references': references,
        'applause_reference_mean_peak_dbfs': round(clap_peak, 3),
        'variant_peak_spreads_db': variant_spreads,
        'files': files,
        'all_reel_index': reel_index,
        'game_demo': demo,
        'failures': failures,
        'passed': not failures,
    }
    (REVIEW / 'AUD-007_checks.json').write_text(json.dumps(checks, indent=2) + '\n')
    print(json.dumps({key: checks[key] for key in ('export_count', 'passed', 'failures')}, indent=2))
    if failures:
        raise SystemExit(1)


if __name__ == '__main__':
    main()
