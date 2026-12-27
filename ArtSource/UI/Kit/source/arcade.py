"""UI-018 / ART-033: the arcade look's frames and stickers, drawn at 4x and reduced. python3 arcade.py -> Resources/UI/Kit/frames + slices.json"""
import json, math, os, random
import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter
HERE = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.join(HERE, '../../../../Assets/Trainoro/Resources/UI/Kit/frames'); K = 4
NAVY = (9, 20, 54)

def mask(w, h, r, box=None):
    m = Image.new('L', (w * K, h * K)); x0, y0, x1, y1 = box or (0, 0, w, h)
    ImageDraw.Draw(m).rounded_rectangle((x0 * K, y0 * K, x1 * K - 1, y1 * K - 1), r * K, fill=255); return m
def grad(w, h, stops):
    y = np.linspace(0, 1, h * K); a = np.stack([np.interp(y, [s[0] for s in stops], [s[1][c] for s in stops]) for c in range(3)], -1)
    return Image.fromarray(np.repeat(a[:, None], w * K, 1).round().astype(np.uint8), 'RGB').convert('RGBA')
def put(im, layer, m, alpha=1.0):
    l = layer.copy() if isinstance(layer, Image.Image) else Image.new('RGBA', im.size, layer + (255,)); l.putalpha(m.point(lambda v: int(v * alpha))); im.alpha_composite(l)
def save(im, name, border=None):
    w, h = im.size; a = np.asarray(im, np.float32) / 255; a[..., :3] *= a[..., 3:]                                      # reduce premultiplied: no dark fringe
    a = a.reshape(h // K, K, w // K, K, 4).mean((1, 3)); al = np.maximum(a[..., 3:], 1e-4); a[..., :3] = np.where(a[..., 3:] > 0, a[..., :3] / al, 1)
    Image.fromarray((np.clip(a, 0, 1) * 255).round().astype(np.uint8), 'RGBA').save(f'{OUT}/{name}.png')
    if border:
        p = f'{OUT}/slices.json'; d = json.load(open(p)); d[name + '.png'] = dict(zip(('left', 'bottom', 'right', 'top'), border)); json.dump(d, open(p, 'w'), indent=2); open(p, 'a').write('\n')
new = lambda w, h: Image.new('RGBA', (w * K, h * K))

def window():
    w = h = 176; im = new(w, h)
    put(im, NAVY, mask(w, h, 40))                                                                                       # dark outline
    put(im, grad(w, h, [(0, (255, 205, 84)), (.35, (255, 152, 32)), (1, (222, 88, 10))]), mask(w, h, 37, (3, 3, w - 3, h - 3)))  # orange edge
    put(im, (255, 236, 170), ImageChops.subtract(mask(w, h, 36, (4, 4, w - 4, h - 4)), mask(w, h, 36, (4, 7, w - 4, h - 1))), .8)
    put(im, NAVY, mask(w, h, 29, (12, 12, w - 12, h - 12)))
    put(im, grad(w, h, [(0, (38, 92, 196)), (.3, (27, 66, 152)), (.72, (17, 40, 104)), (1, (13, 30, 82))]), mask(w, h, 27, (14, 14, w - 14, h - 14)))
    put(im, (120, 178, 255), ImageChops.subtract(mask(w, h, 27, (14, 14, w - 14, h - 14)), mask(w, h, 27, (14, 16, w - 14, h - 12))), .55)
    save(im, 'window', (44, 44, 44, 44))
def window_calm():
    """The same frame for windows full of text and numbers: bright only at the top, then plain dark blue."""
    w = h = 176; im = new(w, h)
    put(im, NAVY, mask(w, h, 40)); put(im, grad(w, h, [(0, (255, 205, 84)), (.35, (255, 152, 32)), (1, (222, 88, 10))]), mask(w, h, 37, (3, 3, w - 3, h - 3)))
    put(im, (255, 236, 170), ImageChops.subtract(mask(w, h, 36, (4, 4, w - 4, h - 4)), mask(w, h, 36, (4, 7, w - 4, h - 1))), .8); put(im, NAVY, mask(w, h, 29, (12, 12, w - 12, h - 12)))
    put(im, grad(w, h, [(0, (36, 88, 190)), (.08, (34, 82, 178)), (.40, (17, 40, 98)), (1, (12, 28, 74))]), mask(w, h, 27, (14, 14, w - 14, h - 14)))
    put(im, (120, 178, 255), ImageChops.subtract(mask(w, h, 27, (14, 14, w - 14, h - 14)), mask(w, h, 27, (14, 16, w - 14, h - 12))), .55); save(im, 'window_calm', (44, 44, 44, 72))
def edge():
    """A thin orange edge laid over the small panels of the hall view (their fill keeps its own colour)."""
    w = h = 128; im = new(w, h); o = mask(w, h, 24)
    put(im, NAVY, ImageChops.subtract(o, mask(w, h, 18, (6, 6, w - 6, h - 6)))); put(im, grad(w, h, [(0, (255, 196, 74)), (.4, (255, 150, 32)), (1, (226, 94, 12))]), ImageChops.subtract(mask(w, h, 23, (1, 1, w - 1, h - 1)), mask(w, h, 19, (5, 5, w - 5, h - 5))))
    save(im, 'edge', (26, 26, 26, 26))
def panel_fill():
    """White, tinted in code, opaque; a touch lighter at the top."""
    w = h = 128; im = new(w, h); put(im, grad(w, h, [(0, (255, 255, 255)), (.5, (222, 222, 226)), (1, (205, 205, 212))]), mask(w, h, 24)); save(im, 'panel_fill', (26, 26, 26, 26))
def button():
    """White, tinted in code: glossy top, darker lower edge."""
    w, h = 96, 96; im = new(w, h); m = mask(w, h, 20)
    put(im, (30, 34, 58), m); put(im, (112, 112, 126), mask(w, h, 18, (2, 2, w - 2, h - 2))); face = mask(w, h, 18, (2, 2, w - 2, h - 9)); put(im, grad(w, h, [(0, (255, 255, 255)), (.45, (236, 236, 240)), (.93, (205, 205, 214))]), face)
    put(im, (255, 255, 255), ImageChops.subtract(mask(w, h, 16, (4, 4, w - 4, h - 11)), mask(w, h, 16, (4, 6, w - 4, h - 9))), .9)
    save(im, 'button_gloss', (22, 26, 22, 24))
def card():
    w = h = 112; im = new(w, h)
    put(im, NAVY, mask(w, h, 22)); put(im, (92, 146, 238), mask(w, h, 20, (2, 2, w - 2, h - 5)))
    put(im, grad(w, h, [(0, (50, 104, 206)), (.5, (33, 74, 164)), (1, (24, 55, 130))]), mask(w, h, 17, (5, 5, w - 5, h - 8))); save(im, 'card_arcade', (26, 28, 26, 26))
def ribbon():
    w, h = 224, 88; im = new(w, h); d = ImageDraw.Draw(im); k = lambda *p: [(x * K, y * K) for x, y in p]
    for s in (0, 1):                                                                                                    # the folded tails
        f = (lambda x: x) if s == 0 else (lambda x: w - x)
        d.polygon(k((f(2), 22), (f(64), 22), (f(64), 84), (f(2), 84), (f(20), 53)), fill=NAVY + (255,)); d.polygon(k((f(9), 26), (f(60), 26), (f(60), 80), (f(9), 80), (f(25), 53)), fill=(196, 74, 8, 255))
        d.polygon(k((f(36), 70), (f(64), 70), (f(64), 84)), fill=(90, 28, 4, 255))
    body = (34, 2, w - 34, 74); put(im, NAVY, mask(w, h, 14, body))
    put(im, grad(w, h, [(0, (255, 190, 66)), (.4, (255, 146, 28)), (.84, (232, 98, 12)), (1, (232, 98, 12))]), mask(w, h, 11, (37, 5, w - 37, 71)))
    put(im, (255, 238, 180), ImageChops.subtract(mask(w, h, 9, (39, 7, w - 39, 69)), mask(w, h, 9, (39, 10, w - 39, 72))), .85)
    put(im, (170, 58, 4), ImageChops.subtract(mask(w, h, 9, (39, 7, w - 39, 69)), mask(w, h, 9, (39, 4, w - 39, 65))), .6); save(im, 'ribbon', (80, 0, 80, 0))
def round_button():
    w = 96; im = new(w, w); put(im, NAVY, mask(w, w, 48)); put(im, (255, 255, 255), mask(w, w, 44, (4, 4, w - 4, w - 4))); put(im, (150, 150, 160), mask(w, w, 40, (8, 8, w - 8, w - 8)))
    put(im, grad(w, w, [(0, (255, 255, 255)), (.5, (232, 232, 238)), (1, (205, 205, 214))]), mask(w, w, 38, (8, 8, w - 8, w - 13))); save(im, 'round_gloss')
def rays():
    w, h = 456, 200; y, x = np.mgrid[0:h * K, 0:w * K].astype(np.float32) / K; dx, dy = x - w / 2, y - h * .54; a = np.arctan2(dy, dx); r = np.hypot(dx, dy * 1.2) / (w / 2)
    s = np.clip(np.sin(a * 12) * r * 60, -1, 1)[..., None] * .5 + .5; g = np.exp(-(r / .55) ** 2)[..., None]
    c = np.array([58, 134, 236]) * s + np.array([44, 112, 214]) * (1 - s); c = c * (1 - g * .62) + np.array([196, 232, 255]) * g * .62; c *= (1 - np.clip(r - .7, 0, 1)[..., None] * .5)
    im = Image.fromarray(np.clip(c, 0, 255).astype(np.uint8), 'RGB').convert('RGBA'); im.putalpha(mask(w, h, 16)); save(im, 'sunburst')
def tag():
    w, h = 128, 56; im = new(w, h); d = ImageDraw.Draw(im); k = lambda *p: [(x * K, y * K) for x, y in p]
    def shape(i, fill):
        m = Image.new('L', im.size); q = ImageDraw.Draw(m); q.rounded_rectangle((26 * K, i * K, (w - i) * K, (h - i) * K), 10 * K, fill=255); q.polygon(k((i * 1.5, h / 2), (30, i), (44, i), (44, h - i), (30, h - i)), fill=255); put(im, fill, m)
    shape(0, NAVY); shape(3, grad(w, h, [(0, (255, 236, 130)), (.5, (255, 208, 62)), (1, (246, 166, 22))])); d.ellipse((20 * K, 22 * K, 32 * K, 34 * K), fill=NAVY + (255,)); save(im, 'tag', (46, 0, 16, 0))
def sticker():
    w = 128; im = new(w, w); c = w * K / 2
    for rad, dip, col in ((62, 9, (255, 255, 255)), (56, 8, (236, 44, 40))):
        ImageDraw.Draw(im).polygon([(c + math.cos(i * math.pi / 16) * (rad - (dip if i % 2 else 0)) * K, c + math.sin(i * math.pi / 16) * (rad - (dip if i % 2 else 0)) * K) for i in range(32)], fill=col + (255,))
    save(im, 'sticker')
def paper():
    """A sheet of newsprint with a soft shadow (9-slice)."""
    w = h = 160; random.seed(3); im = new(w, h); sh = Image.new('L', im.size); ImageDraw.Draw(sh).rectangle((14 * K, 16 * K, (w - 14) * K, (h - 8) * K), fill=150); put(im, (0, 0, 0), sh.filter(ImageFilter.GaussianBlur(6 * K)))
    m = Image.new('L', im.size); e = lambda v: (v + random.uniform(-.35, .35)) * K; a, b = 12, w - 12
    ImageDraw.Draw(m).polygon([(e(a + i * 4), e(a)) for i in range(34)] + [(e(b), e(a + i * 4)) for i in range(34)] + [(e(b - i * 4), e(b)) for i in range(34)] + [(e(a), e(b - i * 4)) for i in range(34)], fill=255)
    put(im, grad(w, h, [(0, (250, 245, 230)), (1, (238, 229, 206))]), m); save(im, 'paper', (30, 30, 30, 30))
def rule():
    """A line whose long edges stay soft when it is tilted."""
    im = new(8, 8); put(im, (255, 255, 255), mask(8, 8, 0, (0, 2, 8, 6))); save(im, 'rule', (1, 3, 1, 3))
def stamp():
    """A postage stamp with a bat and a ball (no text)."""
    w, h = 96, 112; im = new(w, h); m = mask(w, h, 0, (5, 5, w - 5, h - 5)); d = ImageDraw.Draw(m)
    for i in range(9): x = (8 + i * 10) * K; [d.ellipse((x - 3 * K, y - 3 * K, x + 3 * K, y + 3 * K), fill=0) for y in (5 * K, (h - 5) * K)]
    for i in range(10): y = (11 + i * 10) * K; [d.ellipse((x - 3 * K, y - 3 * K, x + 3 * K, y + 3 * K), fill=0) for x in (5 * K, (w - 5) * K)]
    put(im, (0, 0, 0), m.filter(ImageFilter.GaussianBlur(3 * K)), .45); put(im, (252, 250, 244), m); put(im, grad(w, h, [(0, (64, 140, 240)), (1, (24, 70, 176))]), mask(w, h, 3, (14, 14, w - 14, h - 14)))
    b = new(w, h); q = ImageDraw.Draw(b); q.rounded_rectangle((43 * K, 60 * K, 53 * K, 92 * K), 3 * K, fill=(214, 150, 84, 255)); q.ellipse((26 * K, 20 * K, 70 * K, 68 * K), fill=(236, 60, 40, 255)); q.rectangle((38 * K, 62 * K, 58 * K, 69 * K), fill=(214, 150, 84, 255))
    im.alpha_composite(b.rotate(-28, Image.BICUBIC, center=(48 * K, 54 * K))); ImageDraw.Draw(im).ellipse((60 * K, 74 * K, 76 * K, 90 * K), fill=(255, 196, 60, 255)); save(im, 'stamp')
for f in (stamp, rule, window, window_calm, panel_fill, edge, button, card, ribbon, round_button, rays, tag, sticker, paper): f()
