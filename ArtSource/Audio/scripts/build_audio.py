#!/usr/bin/env python3
"""AUD-001 original synthesis. Run: python3 ArtSource/Audio/scripts/build_audio.py

Requires numpy and /usr/bin/ffmpeg. Single sequential job; ffmpeg children
are awaited, use one thread, and never overlap. No Blender or Unity access.
Rebuilds only this job's named outputs. Sources and implementation: CC0-1.0.
"""
from pathlib import Path
import hashlib
import json
import math
import re
import subprocess
import wave

import numpy as np

ROOT = Path(__file__).resolve().parents[1]
SPEC = json.loads((ROOT / 'sources/synthesis.json').read_text())
SR = SPEC['sample_rate']
RNG = np.random.default_rng(SPEC['seed'])
EXPORT = ROOT / 'export'
REVIEW = ROOT / 'review'
for folder in (EXPORT, REVIEW):
    folder.mkdir(parents=True, exist_ok=True)
CLIPS = {}
META = {}


def times(seconds):
    return np.arange(round(seconds * SR)) / SR


def noise(n, low, high):
    """FFT shaped noise with smooth band edges; no external sample input."""
    f = np.fft.rfftfreq(n, 1 / SR)
    spectrum = np.fft.rfft(RNG.standard_normal(n))
    mask = (1 - np.exp(-(f / max(low, 1)) ** 4)) * np.exp(-(f / high) ** 4)
    x = np.fft.irfft(spectrum * mask, n=n)
    return x / max(np.std(x), 1e-12)


def envelope(t, decay, attack=0.0004):
    return (1 - np.exp(-t / attack)) * np.exp(-t / decay)


def modes(t, frequencies, decays, weights):
    x = np.zeros(len(t))
    for f, decay, weight in zip(frequencies, decays, weights):
        # A slight impact pitch relaxation avoids a static oscillator timbre.
        phase = 2 * np.pi * f * (t + 0.00016 * (1 - np.exp(-t / .003)))
        x += weight * np.sin(phase) * envelope(t, decay)
    return x


def finish(x, peak):
    x = np.asarray(x, dtype=np.float64).copy()
    x -= np.mean(x)
    fade = min(round(.004 * SR), len(x) // 4)
    x[-fade:] *= np.linspace(1, 0, fade) ** 2
    x[:12] *= np.linspace(0, 1, 12)
    x *= 10 ** (peak / 20) / max(np.max(np.abs(x)), 1e-12)
    return x


def write(path, x):
    assert np.max(np.abs(x)) < 1, f'Clipping before quantization: {path}'
    # Seeded TPDF dither, kept below one 16-bit least significant bit.
    dither = (RNG.random(len(x)) - RNG.random(len(x))) / 65536
    pcm = np.rint(np.clip(x + dither, -1, 32767 / 32768) * 32768).astype('<i2')
    with wave.open(str(path), 'wb') as out:
        out.setparams((1, 2, SR, 0, 'NONE', 'not compressed'))
        out.writeframes(pcm.tobytes())


def add(name, x, peak, limits, recipe):
    x = finish(x, peak)
    write(EXPORT / (name + '.wav'), x)
    CLIPS[name] = x
    META[name] = {'duration_limits_s': limits, 'recipe': recipe, 'target_peak_dbfs': peak}


def insert(dst, src, start, gain=1):
    offset = round(start * SR)
    count = min(len(src), len(dst) - offset)
    if count > 0:
        dst[offset:offset + count] += src[:count] * gain


def impact(seconds, kind, i):
    t = times(seconds)
    pitch = .92 + .033 * i
    if kind == 'bat':
        x = modes(t, np.array([510, 940, 1670, 2830]) * pitch,
                  [.019, .012, .007, .0035], [1, .53, .24, .12])
        x += .26 * noise(len(t), 700, 6300) * envelope(t, .0035)
        x += .13 * modes(t, [185], [.012], [1])
    elif kind == 'table':
        x = modes(t, np.array([890, 1760, 3120, 4750]) * pitch,
                  [.024, .012, .006, .003], [1, .62, .32, .12])
        x += .38 * noise(len(t), 1200, 10000) * envelope(t, .002)
        x += .18 * modes(t, [310 * pitch], [.022], [1])
    else:
        x = modes(t, np.array([670, 1380, 2530]) * pitch,
                  [.021, .010, .004], [1, .48, .18])
        x += .22 * noise(len(t), 750, 6500) * envelope(t, .0027)
        x += .22 * modes(t, [170], [.018], [1])
    return x


def note(seconds, frequency):
    t = times(seconds)
    return modes(t, [frequency, frequency * 2.003, frequency * 3.97],
                 [seconds / 5, seconds / 8, seconds / 12], [1, .17, .045])


def lufs(path):
    result = subprocess.run(
        ['/usr/bin/ffmpeg', '-hide_banner', '-nostdin', '-threads', '1',
         '-filter_threads', '1', '-i', str(path), '-af', 'ebur128=peak=true',
         '-f', 'null', '-'], capture_output=True, text=True, check=True)
    values = re.findall(r'I:\s+(-?[\d.]+) LUFS', result.stderr)
    if not values:
        raise RuntimeError(result.stderr)
    return float(values[-1])


# Table order is also the all-clips reel order.
for kind in ('bat', 'table'):
    for i in range(6):
        name = f'ball_{kind}_{i + 1:02}'
        duration = (.125 if kind == 'bat' else .145) + i * .006
        add(name, impact(duration, kind, i), SPEC['peak_dbfs'][f'ball_{kind}'][i],
            [.08, .25 if kind == 'bat' else .3],
            f'{kind} modal impulse; pitch scale {0.92 + .033 * i:.3f}; independent seeded transient')

for i in range(3):
    duration = [1.12, 1.28, 1.43][i]
    x = np.zeros(round(duration * SR))
    onsets = np.array([0, .30, .51, .66, .77, .85, .91]) * (1 + .11 * i)
    for j, onset in enumerate(onsets):
        insert(x, impact(.11, 'floor', i + j * .12), onset, .66 ** j)
    add(f'ball_floor_{i + 1:02}', x, SPEC['peak_dbfs']['ball_floor'][i], [.6, 1.5],
        f'Floor impact train at {onsets.tolist()} s; successive gain 0.66')

for i in range(8):
    t = times(.19 + .012 * i)
    x = .7 * noise(len(t), 60, 1700) * envelope(t, .021 + i * .001)
    x += modes(t, [92 + i * 3, 215 + i * 7], [.028, .016], [1, .33])
    x += .22 * noise(len(t), 1400, 6500) * envelope(t, .007)
    squeak = i in (2, 6)
    if squeak:
        local = np.maximum(0, t - .035)
        phase = 2 * np.pi * (1470 * local + 240 * local ** 2 +
                             6 * np.sin(2 * np.pi * 19 * local) / (2 * np.pi * 19))
        x += .095 * np.sin(phase) * envelope(local, .024, .004) * (t >= .035)
    add(f'step_hall_{i + 1:02}', x, SPEC['peak_dbfs']['step_hall'][i], [.1, .35],
        f'Soft sole noise + floor modes; faint rubber squeak: {squeak}')

for closing in (False, True):
    name = 'door_glass_close' if closing else 'door_glass_open'
    t = times(1.13 if closing else 1.01)
    x = np.zeros(len(t))
    insert(x, modes(times(.12), [820, 2150, 3700], [.014, .009, .004], [.3, .2, .08]), 0)
    # Broad, low-level closer / hinge friction, no cartoon creak.
    x += .035 * noise(len(t), 100, 1800) * np.sin(np.pi * np.minimum(t / t[-1], 1)) ** 2
    thud = modes(times(.22), [115, 245, 590, 1820], [.044, .026, .016, .006], [1, .3, .18, .07])
    insert(x, thud, .76 if closing else .10, .8 if closing else .32)
    add(name, x, SPEC['peak_dbfs'][name], [.5, 1.5], 'Handle click, closer friction, frame thud; glass-panel high modes')

for closing in (False, True):
    name = 'locker_close' if closing else 'locker_open'
    t = times(.67 if closing else .57)
    x = np.zeros(len(t))
    insert(x, modes(times(.10), [1200, 2710], [.01, .006], [.4, .25]), 0)
    insert(x, modes(times(.28), [310, 573, 1117, 2340], [.055, .043, .022, .009],
                    [1, .55, .28, .12]), .24 if closing else .075, 1 if closing else .45)
    x += .025 * noise(len(t), 550, 4200) * envelope(t, .1, .004)
    add(name, x, SPEC['peak_dbfs'][name], [.3, .9], 'Latch impulse + short inharmonic thin-metal panel modes')

ui = {}
t = times(.055)
ui['ui_click'] = (.5 * noise(len(t), 400, 4500) * envelope(t, .003) +
                  modes(t, [650, 1440], [.006, .003], [1, .15]))
for name, duration, events in (
    ('ui_confirm', .32, [(0, 620, .19, 1), (.085, 830, .22, .85)]),
    ('ui_back', .18, [(0, 510, .16, 1), (.045, 405, .13, .45)]),
    ('ui_error', .28, [(0, 380, .17, 1), (.095, 340, .17, .8)]),
    ('ui_goal', .91, [(0, 660, .27, 1), (.115, 830, .30, .9),
                     (.23, 990, .36, .8), (.36, 1320, .52, .65)])):
    x = np.zeros(round(duration * SR))
    for start, freq, seconds, gain in events:
        insert(x, note(seconds, freq), start, gain)
    ui[name] = x
t = times(.43)
ui['ui_cash'] = modes(t, [2210, 3553, 5790], [.038, .025, .014], [1, .3, .12])
insert(ui['ui_cash'], modes(times(.22), [2790, 4472], [.035, .02], [1, .23]), .065, .7)
t = times(.235)
ui['ui_place'] = modes(t, [155, 360, 1070], [.029, .016, .004], [1, .32, .25])
ui['ui_place'] += .15 * noise(len(t), 700, 4600) * envelope(t, .003)
for name, limit in [('ui_click', .08), ('ui_confirm', .4), ('ui_back', .2),
                    ('ui_error', .35), ('ui_cash', .6), ('ui_place', .3), ('ui_goal', 1.2)]:
    add(name, ui[name], SPEC['peak_dbfs'][name], [0, limit],
        'Original short modal / sine cue; click and place include shaped transient noise')

# 60 s room tone: no sampled speech, no balls, no discrete repeating events.
# Extend noise by 2 s, overlap tail into head with equal-power crossfade.
period = 60
crossfade = 2
t = times(period + crossfade)
bed = .9 * noise(len(t), 45, 600) + .13 * noise(len(t), 450, 4800)
# Nonverbal formant-like filtered noise, slow diffuse swells rather than words.
for low, high, rate, phase in [(300, 920, .073, .5), (750, 1700, .119, 2.1)]:
    swell = (.5 + .5 * np.sin(2 * np.pi * rate * t + phase)) ** 4
    bed += .065 * noise(len(t), low, high) * swell
n = period * SR
m = crossfade * SR
fade = np.linspace(0, np.pi / 2, m)
bed[:m] = bed[n:n + m] * np.cos(fade) + bed[:m] * np.sin(fade)
amb = bed[:n].copy()
t = times(period)
# Exact integer cycles through 60 s: seamless hum and slow air-pressure drift.
amb += .16 * np.sin(2 * np.pi * 100 * t) + .055 * np.sin(2 * np.pi * 200 * t)
amb *= 1 + .025 * np.sin(2 * np.pi * t / 15)
amb -= np.mean(amb)
amb *= .025 / np.sqrt(np.mean(amb ** 2))
amb_path = EXPORT / 'amb_hall_loop.wav'
write(amb_path, amb)
measured = lufs(amb_path)
amb *= 10 ** ((SPEC['ambience_lufs_target'] - measured) / 20)
write(amb_path, amb)
CLIPS['amb_hall_loop'] = amb
META['amb_hall_loop'] = {'duration_limits_s': [60, 60],
    'recipe': 'Ventilation + diffuse nonverbal formant noise; 2 s equal-power tail-to-head crossfade; periodic hum',
    'target_lufs': -30}
del bed, t

# Use the actual quantized exports for both review mixes.
def read(path):
    with wave.open(str(path), 'rb') as src:
        params = src.getparams()
        x = np.frombuffer(src.readframes(params.nframes), dtype='<i2').astype(float) / 32768
    return x, params

for name in CLIPS:
    CLIPS[name] = read(EXPORT / (name + '.wav'))[0]
reel_length = sum(len(x) for x in CLIPS.values()) + round(.5 * SR) * (len(CLIPS) - 1)
reel = np.zeros(reel_length)
cursor = 0
reel_index = []
for name, x in CLIPS.items():
    reel[cursor:cursor + len(x)] = x
    reel_index.append({'file': name + '.wav', 'start_s': cursor / SR, 'duration_s': len(x) / SR})
    cursor += len(x) + round(.5 * SR)
write(REVIEW / 'AUD-001_all.wav', reel)
del reel

demo = CLIPS['amb_hall_loop'][:SPEC['demo_seconds'] * SR].copy()
demo_rng = np.random.default_rng(SPEC['seed'] + 1)
events = []
for table, (tempo, gain, offset) in enumerate(zip(SPEC['demo_tempos'], SPEC['demo_gains'], SPEC['demo_offsets'])):
    for onset in np.arange(offset, SPEC['demo_seconds'] - .3, tempo):
        # Modest human timing and per-hit gain variation; table bounce at 70%.
        onset += demo_rng.uniform(-.012, .012)
        for kind, at, scale in [('bat', onset, 1), ('table', onset + tempo * .7, .83)]:
            if at + .2 > SPEC['demo_seconds']:
                continue
            variant = int(demo_rng.integers(1, 7))
            name = f'ball_{kind}_{variant:02}'
            g = gain * scale * demo_rng.uniform(.92, 1.06)
            insert(demo, CLIPS[name], at, g)
            events.append({'table': table + 1, 'time_s': round(float(at), 6), 'clip': name, 'gain': round(float(g), 6)})
# Only a short fade on the review file boundaries, never on the loop source.
demo[:240] *= np.linspace(0, 1, 240)
demo[-960:] *= np.linspace(1, 0, 960)
write(REVIEW / 'AUD-001_rally_demo.wav', demo)
del demo

# Every WAV is inspected from disk, including both review renders.
checks = {'schema_version': 1, 'generator': 'scripts/build_audio.py', 'seed': SPEC['seed'],
          'format_required': {'sample_rate': SR, 'channels': 1, 'bits': 16},
          'lufs_method': 'ffmpeg 6.1.1 ebur128=peak=true on unmodified delivered WAV. Clips below 400 ms can return -70 LUFS (insufficient 400 ms gating window); see warnings. No invented short-clip LUFS.',
          'files': {}, 'warnings': [], 'failures': [], 'all_reel_index': reel_index,
          'rally_demo': {'events': events, 'tempos_s': SPEC['demo_tempos'],
                         'distance_gains': SPEC['demo_gains'], 'listened': False,
                         'verification': 'Numerical format, levels, clipping, event timing, seed/variant diversity, seam and local RMS continuity.'}}
for path in list(EXPORT.glob('*.wav')) + list(REVIEW.glob('*.wav')):
    x, p = read(path)
    peak = float(np.max(np.abs(x)))
    db = 20 * math.log10(max(peak, 1e-12))
    entry = {'duration_s': len(x) / p.framerate, 'sample_rate': p.framerate,
             'channels': p.nchannels, 'bits': p.sampwidth * 8, 'frames': p.nframes,
             'peak_dbfs': round(db, 3), 'integrated_lufs': lufs(path),
             'rms_dbfs': round(20 * math.log10(max(np.sqrt(np.mean(x ** 2)), 1e-12)), 3),
             'dc_offset': round(float(np.mean(x)), 9),
             'clipped_samples': int(np.count_nonzero(np.abs(x) >= 32767 / 32768)),
             'bytes': path.stat().st_size, 'sha256': hashlib.sha256(path.read_bytes()).hexdigest()}
    key = str(path.relative_to(ROOT))
    checks['files'][key] = entry
    if (p.framerate, p.nchannels, p.sampwidth, p.comptype) != (SR, 1, 2, 'NONE'):
        checks['failures'].append(key + ': wrong format')
    if entry['clipped_samples']:
        checks['failures'].append(key + ': clipped samples')
    if path.parent == EXPORT:
        if path.stem not in META:
            checks['failures'].append(key + ': unexpected export')
            continue
        lo, hi = META[path.stem]['duration_limits_s']
        if not lo <= entry['duration_s'] <= hi:
            checks['failures'].append(key + ': duration outside specification')
        if db > -1:
            checks['failures'].append(key + ': peak above -1 dBFS')
        if path.stem != 'amb_hall_loop':
            active = np.flatnonzero(np.abs(x) >= peak * .01)
            entry['attack_delay_ms_at_minus40db'] = round(float(active[0] / SR * 1000), 3)
            if entry['attack_delay_ms_at_minus40db'] > 5:
                checks['failures'].append(key + ': attack after 5 ms')
    if entry['integrated_lufs'] <= -70 and entry['duration_s'] < .4:
        checks['warnings'].append(key + ': ebur128 integrated value -70; clip shorter than 400 ms gating window. Peak/RMS are valid.')

loop = CLIPS['amb_hall_loop']
seam = abs(float(loop[0] - loop[-1]))
loop_stats = checks['files']['export/amb_hall_loop.wav']
loop_stats['loop_seam_sample_jump_full_scale'] = seam
before = float(np.sqrt(np.mean(loop[-SR:] ** 2)))
after = float(np.sqrt(np.mean(loop[:SR] ** 2)))
loop_stats['seam_1s_rms_delta_db'] = round(20 * math.log10(after / before), 4)
# Compare half-second windows around wrap to normal windows: catches a broad dip/pulse.
wrapped = np.concatenate((loop[-SR:], loop[:SR]))
window_rms = [float(np.sqrt(np.mean(loop[i:i + SR // 2] ** 2)))
              for i in range(0, len(loop), SR // 2)]
seam_rms = float(np.sqrt(np.mean(wrapped[3 * SR // 4:5 * SR // 4] ** 2)))
loop_stats['seam_half_second_rms_dbfs'] = round(20 * math.log10(seam_rms), 4)
loop_stats['ordinary_half_second_rms_range_dbfs'] = [round(20 * math.log10(min(window_rms)), 4), round(20 * math.log10(max(window_rms)), 4)]
if seam > .01 or abs(loop_stats['integrated_lufs'] + 30) > 2:
    checks['failures'].append('Ambience LUFS / seam outside specification')
if abs(loop_stats['seam_1s_rms_delta_db']) > 2 or not min(window_rms) * .9 <= seam_rms <= max(window_rms) * 1.1:
    checks['failures'].append('Ambience seam RMS pulse / dip')
checks['variant_groups'] = {}
for group in ('ball_bat', 'ball_table', 'ball_floor', 'step_hall'):
    names = [name for name in CLIPS if name.startswith(group + '_')]
    peaks = [checks['files'][f'export/{name}.wav']['peak_dbfs'] for name in names]
    spread = max(peaks) - min(peaks)
    signatures = {checks['files'][f'export/{name}.wav']['sha256'] for name in names}
    checks['variant_groups'][group] = {'count': len(names), 'unique_files': len(signatures),
        'peak_range_dbfs': [min(peaks), max(peaks)], 'peak_spread_db': round(spread, 3)}
    if spread > 4 or len(signatures) != len(names):
        checks['failures'].append(group + ': variant spread > +/-2 dB or duplicate file')
bat_mean = np.mean([checks['files'][f'export/ball_bat_{i:02}.wav']['peak_dbfs'] for i in range(1, 7)])
ui_mean = np.mean([checks['files'][f'export/{name}.wav']['peak_dbfs'] for name in ui])
checks['ui_vs_bat_peak_difference_db'] = round(float(ui_mean - bat_mean), 3)
if not -8 <= ui_mean - bat_mean <= -4:
    checks['failures'].append('UI vs bat peak difference outside about -6 dB')
checks['rally_demo']['variant_counts'] = {kind: {str(i): sum(e['clip'] == f'ball_{kind}_{i:02}' for e in events) for i in range(1, 7)} for kind in ('bat', 'table')}
checks['rally_demo']['event_count'] = len(events)
checks['exports_expected'] = 35
checks['exports_found'] = len(list(EXPORT.glob('*.wav')))
if checks['exports_found'] != 35:
    checks['failures'].append('Expected exactly 35 export WAVs')
checks['passed'] = not checks['failures']
(REVIEW / 'AUD-001_checks.json').write_text(json.dumps(checks, indent=2) + '\n')

# One provenance row per output, also documenting review data and support files.
licence = '''# AUD-001 provenance and licences

All audio is original mathematical synthesis created for Trainoro TTC. No downloaded
samples, recordings, speech, AI audio generation, accounts, paid packs or external
audio assets were used. All original contributions in this audio delivery are
dedicated under **CC0 1.0 Universal (CC0-1.0)**, to the extent any rights subsist.
Legal text: https://creativecommons.org/publicdomain/zero/1.0/legalcode

Reproduce from the repository root with:
`python3 ArtSource/Audio/scripts/build_audio.py`
Requires Python 3, numpy and `/usr/bin/ffmpeg`. All ffmpeg jobs run sequentially.
Full modal frequencies, envelopes, crossfade and processing are in the script;
seed, mix targets and delivery settings are in `synthesis.json`.
Tool licences are not audio source licences; no ffmpeg/numpy code is embedded in WAVs.
Checksums, timing for the unannounced review reel, demo event schedule and measured
levels are in `review/AUD-001_checks.json`. No narration was added to the reel.

| File (relative to ArtSource/Audio) | Source | Licence | Processing |
|---|---|---|---|
'''
for name in CLIPS:
    licence += f'| `export/{name}.wav` | original synthesis | CC0-1.0 | {META[name]["recipe"]}; ' + ('LUFS calibrated; ' if name == 'amb_hall_loop' else 'peak scaled; 4 ms tail fade; ') + 'TPDF dither; PCM16 mono 48 kHz |\n'
for filename, process in [
    ('review/AUD-001_all.wav', 'All 35 quantized exports concatenated in handoff order, 0.5 s gaps; PCM16'),
    ('review/AUD-001_rally_demo.wav', 'Seeded three-table mix of exported bat/table variants with ambience; distance gains, 70% bounces, 5 ms entry / 20 ms exit fade; PCM16'),
    ('review/AUD-001_checks.json', 'Original measurements and event metadata; Python wave/numpy + ffmpeg ebur128'),
    ('scripts/build_audio.py', 'Original reproducible synthesis, review renderer and numerical validator'),
    ('sources/synthesis.json', 'Original seed, format, peak and mix specification'),
    ('sources/licences.md', 'Original provenance register and CC0 dedication')]:
    licence += f'| `{filename}` | original synthesis / original project work | CC0-1.0 | {process} |\n'
(ROOT / 'sources/licences.md').write_text(licence)
print(json.dumps({'passed': checks['passed'], 'exports': checks['exports_found'],
                  'failures': checks['failures'], 'warnings': len(checks['warnings']),
                  'ambience': loop_stats, 'rally_events': len(events)}, indent=2))
if checks['failures']:
    raise SystemExit(1)
