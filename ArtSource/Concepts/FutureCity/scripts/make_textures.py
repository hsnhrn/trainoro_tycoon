"""CITY-001: the tiling pictures of the first hall (own work, no downloads). python3 make_textures.py  → Assets/Trainoro/Art/Textures/City"""
from PIL import Image, ImageFilter
import numpy as np, os
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '../../../..')); D = ROOT + '/Assets/Trainoro/Art/Textures/City/'; rng = np.random.default_rng(4)
def c(*x): return np.array(x, float)
def save(rgb, a, name): Image.fromarray((np.dstack([np.clip(rgb, 0, 1), np.clip(a, 0, 1)]) * 255).astype('uint8'), 'RGBA').save(D + name)
def noise(n, blur): return np.asarray(Image.fromarray((np.tile(rng.random((n, n)), (3, 3)) * 255).astype('uint8')).filter(ImageFilter.GaussianBlur(blur)), float)[n:2 * n, n:2 * n] / 255 - .5
WHITE, CHAR, ORANGE, BLUE = c(.90, .90, .885), c(.17, .185, .21), c(.93, .40, .10), c(.07, .27, .70)
def front(glass):
    """The outside: 4 m wide, 8 m high, its foot on the ground (dark plinth, orange line or glass with white fins)."""
    W, H = 512, 1024; X, Y = np.meshgrid((np.arange(W) + .5) / W * 4, 8 - (np.arange(H) + .5) / H * 8); rgb = np.zeros((H, W, 3)); a = np.zeros((H, W))
    def bar(m, col, s): rgb[m] = col; a[m] = s
    if glass:
        t = np.clip(Y / 6.5, 0, 1)[..., None]; rgb[:] = c(.10, .17, .24) * (1 - t) + c(.27, .42, .55) * t; rgb += np.array([0, .018, -.012, .01])[np.floor(X).astype(int) % 4][..., None]
        rgb += (.05 * np.clip(1 - abs((X + Y * .55) % 3.1 - 1.2) / .35, 0, 1))[..., None]; a[:] = .93
        bar(abs((X + .5) % 1 - .5) < .022, c(.13, .15, .18), .45); bar(abs((X + 1) % 2 - 1) < .055, c(.88, .89, .89), .45); bar(abs(Y - 2.75) < .03, c(.13, .15, .18), .45)
    else:
        rgb[:] = c(.86, .865, .86); a[:] = .38
        for x in (0, 2, 4): rgb[abs(X - x) < .008] = c(.66, .67, .68)
        rgb[abs(Y - 1.55) < .007] = c(.70, .71, .72); rgb[(Y > .42) & (Y < .48)] = ORANGE
    bar(Y < .42, CHAR, .35); return rgb, a
save(*front(True), 'T_CityGlassFront.png'); save(*front(False), 'T_CityPanelFront.png')
N = 512; X, Y = np.meshgrid((np.arange(N) + .5) / N * 2, 2 - (np.arange(N) + .5) / N * 2); r = np.ones((N, N, 3)) * c(.84, .84, .825) + noise(N, 2)[..., None] * .05; r[abs(X - 1) < .006] = c(.74, .74, .73); save(r, np.ones((N, N)), 'T_CityWall.png')
H, W = 256, 64; Y = (1.2 - (np.arange(H) + .5) / H * 1.2)[:, None] * np.ones((1, W)); r = np.ones((H, W, 3)) * c(.84, .84, .825); r[(Y > .70) & (Y < 1.02)] = BLUE; r[(Y > 1.055) & (Y < 1.115)] = ORANGE; r[Y < .14] = CHAR; save(r, np.ones((H, W)), 'T_CityBand.png')
# the floor: the relief and shine of today's vinyl picture in one even blue
im = np.asarray(Image.open(ROOT + '/Assets/Trainoro/Art/Textures/Look/T_SportsFloorShine.png').convert('RGBA'), float) / 255; L = im[..., :3] @ c(.3, .6, .1); save(c(.13, .42, .80) * (1 + (L / L.mean() - 1) * .6)[..., None], im[..., 3], 'T_CityFloor.png')
# paving: 2 x 2 m, large light slabs (1 x 0.5 m, every other row moved by half)
N = 512; g = np.arange(N) / N * 2; X, Y = np.meshgrid(g, g); row = np.floor(Y / .5).astype(int); XX = (X + (row % 2) * .5) % 2; col = np.floor(XX).astype(int); shade = rng.normal(0, .016, (4, 2))[row % 4, col]
r = np.ones((N, N, 3)) * c(.70, .705, .70) + (shade + noise(N, 1.2) * .16 + noise(N, 14) * .5)[..., None]; j = (np.minimum(XX % 1, 1 - XX % 1) < .006) | (np.minimum(Y % .5, .5 - Y % .5) < .006); r[j] = c(.52, .53, .54); save(r, np.ones((N, N)), 'T_CityPaving.png')
# ---- step 2: the rooms' floors, 2 x 2 m each
N = 512; g = np.arange(N) / N * 2; X, Y = np.meshgrid(g, g); one = np.ones((N, N)); far = noise(N, 22) * .9
def chips(r, n, cols, lo, hi):
    for _ in range(n):
        x, y, s, q, t = rng.random() * 2, rng.random() * 2, rng.uniform(lo, hi), rng.uniform(.5, 1), rng.random() * np.pi; dx, dy = (X - x + 1) % 2 - 1, (Y - y + 1) % 2 - 1; u, v = dx * np.cos(t) + dy * np.sin(t), (dy * np.cos(t) - dx * np.sin(t)) / q; r[abs(u) + abs(v) * .8 + .35 * np.hypot(u, v) < s] = cols[rng.integers(len(cols))]
    return r
r = one[..., None] * c(.835, .82, .79); r = chips(r, 520, [c(.70, .68, .65), c(.74, .72, .68), c(.62, .61, .60), c(.90, .885, .86), c(.80, .62, .48), c(.55, .62, .72)], .006, .018) + noise(N, 1)[..., None] * .05
r[(np.minimum(X % 1, 1 - X % 1) < .004) | (np.minimum(Y % 1, 1 - Y % 1) < .004)] = c(.72, .70, .67); save(r, one, 'T_CityTerrazzo.png')
row = np.floor(X / .125).astype(int); off = np.array([0, .7, .3, 1.1, .5, 1.4, .9, .2, 1.2, .4, .8, 1.5, .1, 1.0, .6, 1.3])[row]; YY = (Y + off) % 2; tone = rng.normal(0, .035, (16, 2))[row, np.floor(YY).astype(int)]; grain = np.asarray(Image.fromarray((np.tile(rng.random((N, N)), (3, 3)) * 255).astype('uint8')).filter(ImageFilter.BoxBlur(1)).resize((3 * N, 3 * N)), float)[N:2 * N, N:2 * N] / 255 - .5
long = np.stack([np.convolve(np.tile(grain[:, i], 3), np.ones(41) / 41, 'same')[N:2 * N] for i in range(N)], 1); r = one[..., None] * c(.72, .55, .37) + (tone + long * .9)[..., None] * c(1, .92, .8); r[(np.minimum(X % .125, .125 - X % .125) < .0025) | (np.minimum(YY % 1, 1 - YY % 1) < .0025)] *= .72; save(r, one, 'T_CityPlanks.png')
r = one[..., None] * c(.66, .655, .64) + (far * .28 + noise(N, 5) * .12 + noise(N, 1) * .05)[..., None]; r[(np.minimum(X % 2, 2 - X % 2) < .003) | (np.minimum(Y % 2, 2 - Y % 2) < .003)] *= .86; save(r, one, 'T_CityScreed.png')
r = one[..., None] * c(.21, .27, .38) + (noise(N, .8) * .16 + .012 * np.sign(np.sin(X * np.pi * 32) * np.sin(Y * np.pi * 32)))[..., None]; save(r, one, 'T_CityCarpet.png')
# ---- step 3: the village halls' front, 4 m wide, 8 m high: warm upright timber slats on a dark foot
W, H = 512, 1024; X, Y = np.meshgrid((np.arange(W) + .5) / W * 4, 8 - (np.arange(H) + .5) / H * 8); slat = np.floor(X / .125).astype(int); tone = rng.normal(0, .045, 32)[slat]; streak = np.repeat(rng.normal(0, .02, (1, W)), H, 0); u = X % .125
r = np.ones((H, W, 3)) * c(.70, .50, .31) + ((tone + streak)[..., None] * c(1, .9, .75)); r *= np.where(u < .022, .38, np.where(u < .034, .8, np.where(u > .115, 1.12, 1.)))[..., None]; r[(Y > .42) & (Y < .48)] = c(.88, .89, .88); r[Y < .42] = CHAR; save(r, np.where(Y < .42, .35, .25), 'T_CityTimberFront.png')
# ---- step 3: the town halls' front, 4 m wide, 8 m high: soft upright ribs in off-white on a dark foot; a plain grey sports floor to be tinted
u = (X % .25) / .25; r = np.ones((H, W, 3)) * c(.86, .85, .82) * (.80 + .22 * np.sqrt(np.clip(1 - (2 * u - 1) ** 2, 0, 1)))[..., None]; r[(Y > .42) & (Y < .48)] = c(.93, .93, .92); r[Y < .42] = CHAR; save(r, np.where(Y < .42, .35, .3), 'T_CityRibFront.png')
save(np.ones(3) * .86 * (1 + (L / L.mean() - 1) * .35)[..., None], im[..., 3], 'T_CitySport.png')
# ---- step 3: the campus halls' front, 4 m wide, 8 m high: dark glass behind groups of upright timber slats, a dark foot
W, H = 512, 1024; X, Y = np.meshgrid((np.arange(W) + .5) / W * 4, 8 - (np.arange(H) + .5) / H * 8); u = X % .25; tone = rng.normal(0, .04, 16)[np.floor(X / .25).astype(int)]
r = np.ones((H, W, 3)) * c(.10, .15, .20) + (.05 * Y / 8)[..., None]; r[abs(Y % 2.7 - .1) < .03] = c(.24, .27, .30); w = u < .10; r[w] = (np.ones((H, W, 3)) * c(.66, .47, .29) + tone[..., None])[w]; r[(u > .10) & (u < .125)] *= .55
r[(Y > .42) & (Y < .48)] = c(.88, .89, .88); r[Y < .42] = CHAR; save(r, np.where((Y < .42) | w, .3, .85), 'T_CitySlatFront.png')
# ---- step 4: Crown Bay's sea, 16 x 16 m: soft ripples from whole waves (so the tiles fit), their slope as relief (stored four times too steep, the material scales it back: finer steps), the colour a little lighter on the crests
N = 512; Y, X = np.meshgrid(np.arange(N) / N, np.arange(N) / N, indexing='ij'); wr = np.random.default_rng(12); h = np.zeros((N, N))
for _ in range(90): kx, ky = wr.integers(-9, 10), wr.integers(2, 15); k = np.hypot(kx, ky); h += np.sin(2 * np.pi * (kx * X + ky * Y) + wr.random() * 6.28) / k ** 1.3
h /= h.std(); gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * N / 2; gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * N / 2; s = .24 / np.hypot(gx, gy).std(); nx, ny = -gx * s, gy * s; nz = 1 / np.sqrt(1 + nx ** 2 + ny ** 2)
save(np.dstack([nx * nz * .5 + .5, ny * nz * .5 + .5, nz * .5 + .5]), np.ones((N, N)), 'T_CityWater_N.png'); w = np.clip(h * .5 + .5, 0, 1)[..., None]; save(c(.04, .27, .38) * (1 - w) + c(.07, .37, .46) * w, np.ones((N, N)), 'T_CityWater.png')
