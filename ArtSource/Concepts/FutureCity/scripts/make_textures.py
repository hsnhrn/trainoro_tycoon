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
