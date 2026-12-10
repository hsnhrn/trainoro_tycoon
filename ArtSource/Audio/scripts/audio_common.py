"""Shared AUD-001 and AUD-003 PCM synthesis and measurement. CC0-1.0."""

import re
import subprocess
import wave

import numpy as np

SR = 48000



def times(seconds):
    return np.arange(round(seconds * SR)) / SR


def noise(rng, n, low, high):
    """FFT shaped noise with smooth band edges; no external sample input."""
    f = np.fft.rfftfreq(n, 1 / SR)
    spectrum = np.fft.rfft(rng.standard_normal(n))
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


def write(path, x, *, rng=None):
    assert np.max(np.abs(x)) < 1, f'Clipping before quantization: {path}'
    # Seeded TPDF dither for new audio. Omit for sample-exact PCM concatenation.
    if rng is not None:
        x = x + (rng.random(len(x)) - rng.random(len(x))) / 65536
    pcm = np.rint(np.clip(x, -1, 32767 / 32768) * 32768).astype('<i2')
    with wave.open(str(path), 'wb') as out:
        out.setparams((1, 2, SR, 0, 'NONE', 'not compressed'))
        out.writeframes(pcm.tobytes())


def insert(dst, src, start, gain=1):
    offset = round(start * SR)
    count = min(len(src), len(dst) - offset)
    if count > 0:
        dst[offset:offset + count] += src[:count] * gain


def lufs(path):
    result = subprocess.run(
        ['/usr/bin/ffmpeg', '-hide_banner', '-nostdin', '-threads', '1',
         '-filter_threads', '1', '-i', str(path), '-af', 'ebur128=peak=true',
         '-f', 'null', '-'], capture_output=True, text=True, check=True)
    values = re.findall(r'I:\s+(-?[\d.]+) LUFS', result.stderr)
    if not values:
        raise RuntimeError(result.stderr)
    return float(values[-1])


def read(path):
    with wave.open(str(path), 'rb') as src:
        params = src.getparams()
        x = np.frombuffer(src.readframes(params.nframes), dtype='<i2').astype(float) / 32768
    return x, params
