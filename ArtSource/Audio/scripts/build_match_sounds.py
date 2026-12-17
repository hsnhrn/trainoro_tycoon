#!/usr/bin/env python3
"""Build and verify AUD-008 match sounds. Original synthesis, CC0-1.0."""

from dataclasses import dataclass, replace
import json
from pathlib import Path
import sys

import numpy as np

sys.dont_write_bytecode = True
from audio_common import SR, finish, insert, noise, read, times, write
from build_play_feedback_sounds import (
    band_percentage, gain, inspect, mallet, note_checks, note_hz, peak, spectrum,
)
from build_room_sounds import handclap

ROOT = Path(__file__).resolve().parents[1]
EXPORT = ROOT / 'export'
REVIEW = ROOT / 'review'
SEED = 418008
WATCH = tuple(f'watch_clap_{i:02}' for i in range(1, 4))
CROWD = tuple(f'crowd_applause_{i:02}' for i in range(1, 4))


@dataclass(frozen=True)
class Cue:
    name: str
    duration: float
    bounds: tuple
    references: tuple
    delta: float
    brightness: float = 0
    notes: tuple = ()  # Onset, MIDI note, amplitude, decay.
    harmony: tuple = ()
    people: int = 0
    whistles: tuple = ()  # Onset, MIDI note, duration.


CUES = (
    Cue('match_game_point', .614, (.4, .8), ('ui_confirm',), -3, .40,
        ((0, 67, .78, .063), (.136, 71, .86, .067), (.282, 74, 1, .073))),
    Cue('match_game_won', .982, (.7, 1.2), ('play_point_you',), 1, .64,
        ((0, 72, .75, .065), (.147, 76, .84, .070),
         (.290, 79, .93, .081), (.474, 84, 1, .108))),
    Cue('match_game_lost', .846, (.6, 1), ('play_point_them',), -2, .28,
        ((0, 67, .85, .075), (.168, 64, .86, .082), (.360, 60, 1, .102))),
    Cue('match_won', 2.162, (1.6, 2.6), ('ui_goal',), 2, .71,
        ((0, 72, .87, .115), (.171, 76, .91, .126), (.340, 79, .96, .149),
         (.597, 81, .87, .148), (.835, 79, .91, .164), (1.122, 84, 1, .245)),
        ((0, 60, .29, .16), (.340, 64, .35, .18), (.597, 65, .36, .18),
         (.835, 62, .34, .18), (1.122, 60, .40, .25), (1.122, 64, .28, .22),
         (1.122, 67, .31, .22))),
    Cue('match_lost', 1.584, (1.2, 2), ('ui_goal',), -2, .24,
        ((0, 69, .79, .108), (.237, 67, .84, .100), (.477, 64, .87, .123),
         (.827, 60, 1, .159)),
        ((0, 65, .21, .16), (.477, 67, .21, .14), (.827, 64, .21, .17))),
    Cue('match_cheer_01', 2.406, (1.5, 3), WATCH, 2.8,
        people=8, whistles=((.228, 79, .313), (.924, 84, .241))),
    Cue('match_cheer_02', 2.674, (1.5, 3), WATCH, 3.2,
        people=10, whistles=((.374, 84, .267), (.714, 79, .363))),
)

# Times are relative to the rally start. Gains retain headroom above the hall bed.
RALLIES = (
    (1.020, (
        (0, 'ball_bat_02'), (.130, 'ball_table_01'), (.310, 'ball_table_03'),
        (.551, 'hit_push_01'), (.804, 'ball_table_04'), (1.026, 'hit_loop_02'),
        (1.288, 'ball_table_02'), (1.518, 'hit_block_01'), (1.759, 'ball_table_05'),
        (2.016, 'hit_push_03'), (2.250, 'ball_net_02'),
    )),
    (5.470, (
        (0, 'ball_bat_03'), (.139, 'ball_table_06'), (.324, 'ball_table_02'),
        (.568, 'hit_push_02'), (.843, 'ball_table_04'), (1.109, 'hit_loop_01'),
        (1.363, 'ball_table_03'), (1.607, 'hit_block_02'), (1.876, 'ball_table_05'),
        (2.124, 'hit_loop_03'), (2.486, 'ball_floor_02'),
    )),
    (11.498, (
        (0, 'ball_bat_04'), (.141, 'ball_table_01'), (.343, 'ball_table_05'),
        (.598, 'hit_push_04'), (.851, 'ball_table_03'), (1.125, 'hit_loop_04'),
        (1.389, 'ball_table_02'), (1.644, 'hit_block_03'), (1.920, 'ball_table_04'),
        (2.166, 'hit_smash_01'), (2.441, 'ball_table_06'), (2.809, 'ball_floor_01'),
    )),
    (21.198, (
        (0, 'ball_bat_05'), (.126, 'ball_table_02'), (.315, 'ball_table_04'),
        (.552, 'hit_push_02'), (.829, 'ball_table_05'), (1.069, 'hit_loop_01'),
        (1.385, 'ball_net_01'),
    )),
)
SCORES = (
    (3.450, 'play_point_you', -8), (3.720, 'match_game_point', -7),
    (8.116, 'play_point_you', -8), (8.516, 'match_game_won', -6),
    (14.467, 'play_point_you', -8), (14.867, 'match_won', -5),
    (15.338, 'match_cheer_01', -1),
    (22.820, 'play_point_them', -8), (23.220, 'match_lost', -5),
)
SILENCE = (19.198, 21.198)


def whistle(rng, midi, duration):
    t = times(duration)
    pitch = note_hz(midi)
    rate = rng.uniform(5.5, 7.5)
    # Bend up to the scale note, then add a small unsteady lip vibrato.
    phase = 2 * np.pi * pitch * (
        t + .052 * .029 * np.expm1(-t / .029)
        + .004 * np.sin(2 * np.pi * rate * t) / (2 * np.pi * rate)
    )
    shape = np.clip(t / .042, 0, 1) * np.clip((duration - t) / .094, 0, 1)
    breath = noise(rng, len(t), 1200, 4800)
    return shape ** 1.4 * (np.sin(phase) + .11 * np.sin(2 * phase) + .085 * breath)


def cheer(cue, rng):
    claps = np.zeros(round(cue.duration * SR))
    schedules = []
    for person in range(cue.people):
        at = 0 if person == 0 else rng.uniform(.048, .408)
        stop = cue.duration - rng.uniform(.09, .66)
        if person == 0:
            stop = cue.duration - .070
        spacing = rng.uniform(.192, .368)
        tone = rng.uniform(.82, 1.15)
        weight = rng.uniform(.43, .95)
        onsets = []
        while at < stop:
            burst = handclap(rng, .051, tone * rng.uniform(.94, 1.06), rng.uniform(.87, 1.1))
            release = 1 - .63 * np.clip((at - .52) / (cue.duration - .52), 0, 1)
            insert(claps, burst, at, weight * release * rng.uniform(.75, 1.16))
            onsets.append(round(at, 5))
            at += spacing * rng.uniform(.74, 1.26)
        schedules.append(onsets)

    whistles = np.zeros_like(claps)
    for onset, midi, duration in cue.whistles:
        insert(whistles, whistle(rng, midi, duration), onset, .19)
    mix = np.tanh(.51 * claps) + whistles
    room = mix.copy()
    for delay, weight in ((.021, .13), (.047, .076), (.082, .041), (.125, .023)):
        insert(room, mix, delay, weight)
    return room, schedules


def whistle_checks(samples, cue):
    events = []
    for onset, midi, duration in cue.whistles:
        start = round((onset + .060) * SR)
        end = round((onset + duration - .070) * SR)
        segment = samples[start:end]
        frequencies = np.fft.rfftfreq(SR, 1 / SR)
        power = np.abs(np.fft.rfft(segment * np.hanning(len(segment)), n=SR)) ** 2
        expected = note_hz(midi)
        band = (frequencies >= expected * .95) & (frequencies <= expected * 1.05)
        measured = frequencies[band][np.argmax(power[band])]
        contrast = 10 * np.log10(power[int(measured)] / np.median(power[band]))
        events.append({
            'onset_s': onset, 'expected_midi': midi, 'expected_hz': round(expected, 2),
            'measured_hz': float(measured), 'error_cents': round(float(1200 * np.log2(measured / expected)), 2),
            'spectral_peak_above_local_median_db': round(float(contrast), 2),
        })
    return events


def make_reel(clips):
    segments, index = [], []
    cursor = 0
    for name, samples in clips.items():
        index.append({'name': name, 'start_frame': cursor, 'frames': len(samples)})
        segments.extend((samples, np.zeros(SR // 2)))
        cursor += len(samples) + SR // 2
    path = REVIEW / 'AUD-008_all.wav'
    write(path, np.concatenate(segments[:-1]))
    samples, stats = inspect(path)
    for event in index:
        start = event['start_frame']
        end = start + event['frames']
        if not np.array_equal(samples[start:end], clips[event['name']]):
            raise ValueError(f"Reel samples differ for {event['name']}")
        if np.any(samples[end:end + SR // 2]):
            raise ValueError(f"Reel gap contains signal after {event['name']}")
    if len(samples) != cursor - SR // 2:
        raise ValueError('Reel length differs from its index')
    return stats, index


def make_demo():
    ambience, _ = read(EXPORT / 'amb_hall_loop.wav')
    room = ambience[:25 * SR] * gain(-6)
    silence_start, silence_end = (round(at * SR) for at in SILENCE)
    fade = round(.10 * SR)
    room[:fade] *= np.linspace(0, 1, fade)
    room[silence_start - fade:silence_start] *= np.linspace(1, 0, fade)
    room[silence_start:silence_end] = 0
    room[silence_end:silence_end + fade] *= np.linspace(0, 1, fade)
    room[-fade:] *= np.linspace(1, 0, fade)
    groups = {name: np.zeros_like(room) for name in ('rally', 'score', 'cheer')}
    events = []

    def place(group, at, name, level):
        clip, _ = read(EXPORT / f'{name}.wav')
        insert(groups[group], clip, at, gain(level))
        events.append({'time_s': round(at, 3), 'file': f'export/{name}.wav', 'gain_db': level,
                       'placed_peak_dbfs': round(peak(clip) + level, 3)})

    for start, rally in RALLIES:
        for at, name in rally:
            place('rally', start + at, name, -6 if name.startswith('ball_table') else -4)
    for at, name, level in SCORES:
        place('cheer' if name.startswith('match_cheer') else 'score', at, name, level)
    path = REVIEW / 'AUD-008_match_demo.wav'
    write(path, room + sum(groups.values()))
    samples, stats = inspect(path)
    if len(samples) != 25 * SR or np.any(samples[silence_start:silence_end]):
        raise ValueError('Demo length or two-second silence is incorrect')
    return stats, {
        'ambience_source': 'export/amb_hall_loop.wav', 'ambience_gain_db': -6,
        'silent_interval_s': SILENCE,
        'component_peaks_dbfs': {key: round(peak(value), 3) for key, value in
                                  {'ambience': room, **groups}.items()},
        'events': sorted(events, key=lambda event: event['time_s']),
    }


def main():
    REVIEW.mkdir(exist_ok=True)
    reference_names = sorted({name for cue in CUES for name in cue.references} | set(CROWD))
    references = {name: inspect(EXPORT / f'{name}.wav')[1] for name in reference_names}
    crowd_floor = min(references[name]['peak_dbfs'] for name in CROWD)
    clips, files, failures = {}, {}, []
    for index, cue in enumerate(CUES):
        rng = np.random.default_rng([SEED, index])
        schedules = []
        if cue.people:
            raw, schedules = cheer(cue, rng)
        else:
            raw = mallet(cue, rng)
            if cue.harmony:
                raw += mallet(replace(cue, notes=cue.harmony, brightness=cue.brightness * .60), rng)
        reference = float(np.mean([references[name]['peak_dbfs'] for name in cue.references]))
        path = EXPORT / f'{cue.name}.wav'
        write(path, finish(raw, min(-1.01, reference + cue.delta)), rng=rng)
        samples, stats = inspect(path)
        clips[cue.name] = samples
        files[f'export/{cue.name}.wav'] = stats
        frequencies, energy = spectrum(samples)
        attack = np.flatnonzero(abs(samples) >= .01 * max(abs(samples)))[0] * 1000 / SR
        notes = note_checks(samples, cue)
        stats.update(
            attack_ms_at_minus40db=round(float(attack), 3),
            level_references=cue.references,
            nominal_level_difference_db=3 if cue.people else cue.delta,
            peak_difference_to_level_reference_db=round(stats['peak_dbfs'] - reference, 3),
            lufs_differences_by_reference={
                name: round(stats['integrated_lufs'] - references[name]['integrated_lufs'], 1)
                for name in cue.references if references[name]['integrated_lufs'] is not None
            },
            energy_pct_below_200_hz=band_percentage(frequencies, energy, 0, 200),
            energy_pct_final_50ms=round(float(100 * np.sum(samples[-SR // 20:] ** 2) / np.sum(samples ** 2)), 4),
            notes=notes,
            harmony=cue.harmony,
        )
        if not cue.bounds[0] <= stats['duration_s'] <= cue.bounds[1] or attack > 5:
            failures.append(f'{cue.name}: duration or attack')
        if abs(stats['peak_difference_to_level_reference_db'] - stats['nominal_level_difference_db']) > 1.5:
            failures.append(f'{cue.name}: relative peak level')
        if any(not event['in_c_major'] or abs(event['error_cents']) > 15 for event in notes):
            failures.append(f'{cue.name}: measured pitch')
        if any(midi % 12 not in (0, 2, 4, 5, 7, 9, 11) for _, midi, _, _ in cue.harmony):
            failures.append(f'{cue.name}: harmony outside C major')
        if stats['energy_pct_below_200_hz'] > 5 or stats['energy_pct_final_50ms'] > .1:
            failures.append(f'{cue.name}: excessive bass or audible cut at end')
        if cue.people:
            stats['clap_onsets_s_by_person'] = schedules
            stats['whistles'] = whistle_checks(samples, cue)
            stats['peak_difference_to_quietest_crowd_db'] = round(stats['peak_dbfs'] - crowd_floor, 3)
            if stats['peak_dbfs'] >= crowd_floor:
                failures.append(f'{cue.name}: peak equals or exceeds larger crowd')
            if any(abs(event['error_cents']) > 25 or event['spectral_peak_above_local_median_db'] < 10
                   for event in stats['whistles']):
                failures.append(f'{cue.name}: whistle pitch or clarity')

    cheers = [files[f'export/{cue.name}.wav'] for cue in CUES if cue.people]
    spread = round(abs(cheers[0]['peak_dbfs'] - cheers[1]['peak_dbfs']), 3)
    if spread > 2 or cheers[0]['sha256'] == cheers[1]['sha256']:
        failures.append('Cheer variant spread or duplicate audio')

    files['review/AUD-008_all.wav'], reel_index = make_reel(clips)
    files['review/AUD-008_match_demo.wav'], demo = make_demo()
    for name, stats in files.items():
        pcm = (stats['sample_rate'], stats['channels'], stats['bits'], stats['compression'])
        if pcm != (SR, 1, 16, 'NONE') or stats['clipped_samples'] or stats['peak_dbfs'] > -1:
            failures.append(f'{name}: PCM format, sample clipping or peak ceiling')

    checks = {
        'generator': 'scripts/build_match_sounds.py',
        'seed': SEED,
        'key': 'C major',
        'export_count': len(clips),
        'level_method': 'Peak dBFS, or mean of reference peaks in dBFS for grouped files',
        'lufs_method': 'Unpadded ffmpeg ebur128, null below the 400 ms integration window',
        'references': references,
        'cheer_peak_spread_db': spread,
        'files': files,
        'all_reel_index': reel_index,
        'match_demo': demo,
        'failures': failures,
        'passed': not failures,
    }
    (REVIEW / 'AUD-008_checks.json').write_text(json.dumps(checks, indent=2) + '\n')
    print(json.dumps({key: checks[key] for key in ('export_count', 'passed', 'failures')}, indent=2))
    if failures:
        raise SystemExit(1)


if __name__ == '__main__':
    main()
