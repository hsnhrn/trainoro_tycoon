"""KI-213, called by restore_hands.py with the system's Python (Pillow): paint_hand_skin.py SOURCE TRIS.json ATLAS..."""
import json
import sys

import numpy as np

RECT = (4 / 1024, 516 / 1024, 504 / 1024)


def paint(path, source, uvs, tone):
    """Skin into every atlas pixel under (and 4 px around) the new hands' faces, in the body's own tone: some atlases were
    brightened after baking, so the skin picture is matched (gain and offset per channel) to the hand pixels still there."""
    from PIL import Image
    atlas = Image.open(path)
    mode = atlas.mode
    px = np.array(atlas.convert("RGBA"))
    size = px.shape[0]
    skin = np.array(Image.open(source).convert("RGB"))
    under = np.zeros((size, size), bool)
    for tri in uvs:
        t = np.array(tri) * size
        lo, hi = np.floor(t.min(0)).astype(int) - 1, np.ceil(t.max(0)).astype(int) + 1
        gx, gy = np.meshgrid(np.arange(lo[0], hi[0]) + .5, np.arange(lo[1], hi[1]) + .5)
        a, b, c = t
        det = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(det) < 1e-9:
            continue
        w1 = ((gx - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (gy - a[1])) / det
        w2 = ((b[0] - a[0]) * (gy - a[1]) - (gx - a[0]) * (b[1] - a[1])) / det
        inside = (w1 > -.05) & (w2 > -.05) & (w1 + w2 < 1.05)
        ys, xs = (gy[inside] - .5).astype(int), (gx[inside] - .5).astype(int)
        under[ys, xs] = True
    grown = under.copy()
    for _ in range(4):
        g = grown.copy()
        g[1:] |= grown[:-1]; g[:-1] |= grown[1:]; g[:, 1:] |= grown[:, :-1]; g[:, :-1] |= grown[:, 1:]
        grown = g
    grown[:, size // 2:] = False      # stay in the skin's quarter
    grown[:size // 2] = False
    ys, xs = np.nonzero(grown)
    u = ((xs + .5) / size - RECT[0]) / RECT[2]
    v = ((ys + .5) / size - RECT[1]) / RECT[2]
    sx = np.clip((u * skin.shape[1]).astype(int), 1, skin.shape[1] - 2)
    sy = np.clip(((1 - v) * skin.shape[0]).astype(int), 1, skin.shape[0] - 2)
    colour = sum(skin[sy + j, sx + i].astype(float) for i in (-1, 0, 1) for j in (-1, 0, 1)) / 9
    rows = size - 1 - ys
    old = px[rows, xs, :3].astype(float)
    if not tone:                                      # the export's atlas: opaque = baked skin; Unity's copy has filled gaps
        had = (px[rows, xs, 3] > 250) & (old.min(1) > 12)
        for c in range(3):
            tone.append([float(x) for x in np.polyfit(colour[had, c], old[had, c], 1)] if had.sum() > 1500 else [1., 0.])
        fitted = np.stack([colour[:, c] * tone[c][0] + tone[c][1] for c in range(3)], 1)
        tone.append(float(np.abs(old[had] - fitted[had]).mean()))
    colour = np.clip(np.stack([colour[:, c] * tone[c][0] + tone[c][1] for c in range(3)], 1), 0, 255)
    px[rows, xs, :3] = np.round(colour)
    px[rows, xs, 3] = 255
    Image.fromarray(px).convert(mode).save(path)
    return int(len(ys)), [round(t[0], 2) for t in tone[:3]], round(tone[3], 1)


if __name__ == "__main__":
    triangles = json.load(open(sys.argv[2]))
    tone = []
    print(json.dumps([paint(p, sys.argv[1], triangles, tone) for p in sys.argv[3:]]))
