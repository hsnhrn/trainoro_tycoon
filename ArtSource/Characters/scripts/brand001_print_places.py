"""BRAND-001: print places on the sport shirts (chest, front below it, back above, back below), measured from the
same surfaces as the chest (review/char006/*_surface.npz, made by char006_print_area.py --stage inspect). Cuts 1 to 3 are quarters
of one atlas with the same layout, so one rectangle in cut 1's quarter serves all. Adds "places" to *_PrintRects.json.
python3 ArtSource/Characters/scripts/brand001_print_places.py   (from the project root; --write to save)"""
import sys, json
import numpy as np
from PIL import Image
from pathlib import Path
R = Path('ArtSource/Characters'); REV = R / 'review/char006'
NAMES = ['Member_A_v2', 'Member_B', 'Member_C', 'Member_D', 'Member_E']
# width (m), centre below the front collar (m), side (-1 front, 1 back), width : height (3 unless given)
# chest: between the badge and cut 3's band of the second colour (0.07 to 0.17 m below the collar); since 2027-01-01 larger than CHAR-006's (still in "designs"; the club's badge is placed from that one)
CHEST = {'Member_A_v2': .26, 'Member_B': .28, 'Member_C': .28, 'Member_D': .25, 'Member_E': .27} # slim bodies: a wider name runs round the side
PLACES = {'chest': (None, .124, -1, 2.7), 'belly': (.20, .262, -1), 'back': (.25, .085, 1), 'backlow': (.21, .275, 1)}
def sample(z, u, v):
    x = np.floor(u - .5).astype(int); y = np.floor(v - .5).astype(int); a = (u - .5 - x)[..., None]; b = (v - .5 - y)[..., None]
    return (z[y, x] * (1 - a) + z[y, x + 1] * a) * (1 - b) + (z[y + 1, x] * (1 - a) + z[y + 1, x + 1] * a) * b
def find(z, width, depth, side, collar, aspect=3):
    s = z[:, :, 1] * side > .02; err = z[:, :, 0] ** 2 + (z[:, :, 2] - (collar - depth)) ** 2; err[~s | ~np.isfinite(err)] = np.inf
    v, u = np.unravel_index(err.argmin(), err.shape); du, dv = z[v, u + 1] - z[v, u], z[v + 1, u] - z[v, u]
    right = np.array([-side * 1., 0, 0]); up = np.array([0, 0, 1.])
    rot = max(range(4), key=lambda r: [du @ right + dv @ up, dv @ right - du @ up, -du @ right - dv @ up, -dv @ right + du @ up][r])
    wide = rot % 2 == 0; su, sv = np.linalg.norm(du), np.linalg.norm(dv); best = None
    for w in np.arange(.8, 1.21, .04):
        for h in np.arange(.75, 1.3, .05):
            a, b = (width * w / su, width / aspect * h / sv) if wide else (width / aspect * h / su, width * w / sv); a, b = round(a), round(b)
            for dx in range(-5, 6):
                for dy in range(-5, 6):
                    x0, y0 = int(u - a // 2 + dx), int(v - b // 2 + dy); U, V = np.meshgrid(np.linspace(x0, x0 + a, 13), np.linspace(y0, y0 + b, 13))
                    if x0 < 2 or y0 < 2 or x0 + a > z.shape[1] - 4 or y0 + b > z.shape[0] - 4: continue
                    p = sample(z, U, V)
                    if not np.isfinite(p).all() or (p[..., 1] * side).min() < .0: continue
                    uh = np.linalg.norm(np.diff(p, axis=1), axis=2); vh = np.linalg.norm(np.diff(p, axis=0), axis=2)
                    W, H = (uh, vh.T) if wide else (vh.T, uh); ww, hh = W.sum(1), H.sum(1)
                    if abs(ww.mean() / hh.mean() - aspect) > .07 * aspect: continue
                    even = W.sum(0) / W.sum(0).mean() # how even the letters are
                    score = abs(ww.mean() - width) * 4 + abs(p[..., 0].mean()) * 12 + abs(p[..., 2].mean() - collar + depth) * 4 + even.std() * .4 + ww.std() * 3
                    if best is None or score < best[0]: best = (score, [x0, y0, x0 + a, y0 + b], rot, ww.mean(), hh.mean(), even.min(), even.max(), p[..., 0].mean(), p[..., 2].mean() - collar)
    return best
def body(n):
    full = np.load(REV / f'{n}_Sport1_surface.npz')['xyz']; z = full[:512, 512:]; f = np.isfinite(z).all(2) & (abs(z[:, :, 0]) < .025) & (z[:, :, 1] < -.04); collar = z[:, :, 2][f].max()
    m = np.array(Image.open(R / 'export' / n / f'{n}_OutfitsMask.png'))[::-1]; places = {}
    for k, (w, d, s, *a) in PLACES.items():
        b = find(z, w or CHEST[n], d, s, collar, *a)
        if b is None: print(n, k, 'NONE'); continue
        x0, y0, x1, y1 = b[1]; g = [round(float((m[oy + y0:oy + y1, ox + x0:ox + x1, 1] > 127).mean()), 2) for ox, oy in ((512, 0), (0, 512), (512, 512))]
        print(n, k, b[1], 'turn', b[2], '%.3f x %.3f m, letters %.2f to %.2f, x %.3f z %.3f' % b[3:], 'second colour', g)
        places[k] = {'rect': [(512 + x0) / 1024, y0 / 1024, (512 + x1) / 1024, y1 / 1024], 'rotation': b[2] * 90}
    if '--write' in sys.argv:
        for p in (R / 'export' / n / f'{n}_PrintRects.json', Path('Assets/Trainoro/Art/Characters') / n / f'{n}_PrintRects.json'):
            j = json.loads(p.read_text()); j['places'] = places; p.write_text(json.dumps(j, indent=2) + '\n')
if __name__ == '__main__':
    from multiprocessing import Pool
    with Pool(5) as p: p.map(body, NAMES)
