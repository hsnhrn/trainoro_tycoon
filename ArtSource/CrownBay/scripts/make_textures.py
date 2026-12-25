"""REGION-001: Crown Bay's tileable floor, facade and roof textures (procedural, 1024 px). Run: python3 make_textures.py"""
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter

OUT = Path(__file__).resolve().parents[1] / 'textures'
N = 1024
rng = np.random.default_rng(7)


def noise(octaves, seed=0):
    """Tileable noise 0..1 (band-limited in the frequency domain, so it wraps)."""
    r = np.random.default_rng(seed)
    f = np.fft.fft2(r.standard_normal((N, N)))
    k = np.hypot(*np.meshgrid(np.fft.fftfreq(N) * N, np.fft.fftfreq(N) * N))
    k[0, 0] = 1e9
    a = np.real(np.fft.ifft2(f * k ** -octaves * (k < 220)))
    return (a - a.min()) / (a.max() - a.min())


def mix(a, b, t):
    t = np.clip(t, 0, 1)[..., None]
    return np.asarray(a, float) * (1 - t) + np.asarray(b, float) * t


def veins(seed, width):
    n = noise(1.9, seed)
    return np.exp(-((n - .5) / width) ** 2)


def save(name, rgb):
    Image.fromarray(np.uint8(np.clip(rgb, 0, 1) * 255)).save(OUT / f'{name}.png')


y, x = np.mgrid[0:N, 0:N]


def grid(cells, px):
    """1 on the joints of a cells x cells grid."""
    s = N // cells
    d = np.minimum(np.minimum(x % s, s - x % s), np.minimum(y % s, s - y % s))
    return np.clip(1.5 - d / px, 0, 1)


def marble(base, vein, seed):
    v = .75 * veins(seed, .010) + .45 * veins(seed + 1, .006)
    return mix(mix(base, np.asarray(vein) * .5 + np.asarray(base) * .5, noise(1.6, seed + 2) * .5), vein, v)


gold = (.80, .60, .24)
# room floors (2 m tile)
save('T_Room_Marble', mix(marble((.93, .92, .90), (.62, .60, .58), 11), (.70, .68, .65), grid(2, 1.2) * .8))
save('T_Room_BlackGold', mix(marble((.055, .055, .065), (.30, .24, .13), 21), gold, grid(2, 5)))
led = np.zeros((N, N, 3)) + (.035, .045, .07)
glow = np.asarray(Image.fromarray(np.uint8(grid(2, 6) * 255)).filter(ImageFilter.GaussianBlur(16)), float) / 255
led = mix(led, (.05, .35, .5), glow * 1.2)
led = mix(led, (.25, .9, 1), grid(2, 4))
save('T_Room_LedCourt', led)
save('T_Room_LedCourt_Emission', mix(np.zeros((N, N, 3)), (.12, .75, 1), np.clip(grid(2, 4) + glow * .35, 0, 1)))
# the hall: a championship-red court floor with a gold inlay (4 m tile)
red = mix((.42, .05, .07), (.50, .08, .09), noise(1.2, 31))
save('T_Site_Crown_Floor', mix(red, gold, grid(1, 4)))
# facade: pale limestone panels with bronze joints (3 m tile, 2 x 4 panels)
stone = mix((.90, .86, .78), (.80, .75, .66), noise(1.3, 41))
sx, sy = N // 2, N // 4
panel = rng.random((4, 2)) * .06 - .03
stone = stone + np.repeat(np.repeat(panel, sy, 0), sx, 1)[..., None]
d = np.minimum(np.minimum(x % sx, sx - x % sx), np.minimum(y % sy, sy - y % sy))
save('T_Site_Crown_Facade', mix(stone, (.45, .34, .20), np.clip(1.6 - d / 2.5, 0, 1)))
# roof: dark standing seam metal (4 m tile, 8 seams)
sm = N // 8
seam = np.clip(1.6 - np.minimum(x % sm, sm - x % sm) / 4, 0, 1)
save('T_Site_Crown_Roof', mix(mix((.13, .15, .19), (.17, .19, .24), noise(1.0, 51)), (.34, .37, .44), seam))
print('ok', sorted(p.name for p in OUT.glob('*.png')))
