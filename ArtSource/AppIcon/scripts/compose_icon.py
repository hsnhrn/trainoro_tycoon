"""Icon layers from the Blender render: python3 compose_icon.py FG.png plain|coins|crown. Writes export/ (Android layers, store 512) and review/sheet.png."""
import sys, os, math, numpy as np
from PIL import Image, ImageDraw, ImageFilter
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); N = 1024; kind = sys.argv[2]
src = Image.open(sys.argv[1]).convert('RGBA'); a = np.array(src.getchannel('A')) > 20
ys, xs = np.nonzero(a); P = np.stack([xs, ys], 1).astype(float); P = P[::7]
c = P.mean(0)                                   # smallest circle round the picture (simple descent)
for i in range(4000):
    d = P - c; far = P[np.argmax((d ** 2).sum(1))]; c += (far - c) / (i + 2)
r = math.sqrt(((P - c) ** 2).sum(1).max())
def place(radius):                              # circle of the picture -> centred with this radius
    s = radius / r; w = round(src.width * s); im = src.resize((w, w), Image.LANCZOS); o = Image.new('RGBA', (N, N))
    o.paste(im, (round(N / 2 - c[0] * s), round(N / 2 - c[1] * s))); return o
def ground(kind):
    y, x = np.mgrid[0:N, 0:N] / N; t = np.clip(((x - .32) ** 2 + (y - .25) ** 2) ** .5 / 1.0, 0, 1)[..., None]
    lo, hi = {'blue': ((44, 116, 226), (8, 26, 74)), 'orange': ((255, 176, 62), (232, 92, 14))}[kind]
    im = Image.fromarray((np.array(lo) * (1 - t) + np.array(hi) * t).astype('uint8')).convert('RGBA')
    big = Image.new('RGBA', (N * 2, N * 2)); d = ImageDraw.Draw(big)   # the table's white centre line, running away
    d.polygon([(-100, 1500), (-100, 1610), (2148, 560), (2148, 505)], fill=(255, 255, 255, 215 if kind == 'blue' else 190))
    im.alpha_composite(big.resize((N, N), Image.LANCZOS)); return im
def shadow(fg):
    m = fg.getchannel('A').filter(ImageFilter.GaussianBlur(20)).point(lambda v: int(v * .5)); s = Image.new('RGBA', (N, N))
    s.paste((3, 8, 28, 255), (18, 30), m); return s
def full(fg, bg): o = bg.copy(); o.alpha_composite(shadow(fg)); o.alpha_composite(fg); return o
def cut(im, shape, px):                          # what a launcher shows: the middle 72 of 108 dp
    k = round(N / 6); im = im.crop((k, k, N - k, N - k)).resize((px * 4, px * 4), Image.LANCZOS); m = Image.new('L', im.size); d = ImageDraw.Draw(m)
    d.ellipse((0, 0, px * 4 - 1, px * 4 - 1), fill=255) if shape == 'circle' else d.rounded_rectangle((0, 0, px * 4 - 1, px * 4 - 1), px, fill=255)
    im.putalpha(m); return im.resize((px, px), Image.LANCZOS)
fgA, fgS = place(N * 33 / 108), place(N * .46)   # Android: inside the safe 66 dp circle; store picture: larger
fgLayer = shadow(fgA); fgLayer.alpha_composite(fgA); fgLayer.resize((432, 432), Image.LANCZOS).save(f'{root}/export/icon_foreground_{kind}_432.png')
sheet = Image.new('RGB', (1500, 1040), (236, 238, 242))
for i, k in enumerate(('blue', 'orange')):
    bg = ground(k); y = 20 + i * 510
    bg.convert('RGB').resize((432, 432), Image.LANCZOS).save(f'{root}/export/icon_background_{k}_432.png')
    st = full(fgS, bg).convert('RGB').resize((512, 512), Image.LANCZOS); st.save(f'{root}/export/icon_store_{kind}_{k}_512.png'); sheet.paste(st.resize((490, 490)), (20, y))
    A = full(fgA, bg); x = 540
    for shape in ('circle', 'square'):
        for px in (260, 96, 48):
            q = cut(A, shape, px); sheet.paste(q, (x, y + (0 if shape == 'circle' else 0) + (260 - px) // 2 + (0 if x < 1000 else 0)), q); x += px + 16
    ImageDraw.Draw(sheet).rectangle((540, y + 290, 1470, y + 470), fill=(24, 27, 34)); x = 570
    for px in (144, 96, 72, 48):
        q = cut(A, 'square', px); sheet.paste(q, (x, y + 380 - px // 2), q); x += px + 40
sheet.save(f'{root}/review/sheet_{kind}.png'); print('circle', c, r)
