"""BRAND-001: Trainoro's own prints. Run from the project root: python3 ArtSource/ClubItems/barriers/make_barriers.py
1. TrainoroBarrier.png (1024 x 512): two barrier prints above each other, each shown 3.24 : 1 (1.88 x 0.58 m).
2. TrainoroShirt.png (384 x 128): bat and name in one colour (white on black = where the ink goes) for the shirts.
3. powered_by.png: the small line for the game's title (packed by AppIcon/scripts/pack_title_parts.py, store banner).
Font Ubuntu and the app icon as in ../posters/make_posters.py."""
import sys, os, math
sys.path.insert(0, 'ArtSource/ClubItems/posters'); sys.dont_write_bytecode = True
from make_posters import F, icon, screen
from PIL import Image, ImageDraw, ImageFilter
HERE, OUT, L = 'ArtSource/ClubItems/barriers/', 'Assets/Trainoro/Resources/Decor/', Image.LANCZOS
NIGHT, VIOLET, PINK, WHITE = (22, 9, 40), (124, 58, 237), (255, 107, 107), (255, 255, 255)
def ground(w, h, a, b, x0, x1):
    im = Image.new('RGB', (w, 1)); im.putdata([tuple(round(p + (q - p) * min(1, max(0, (x - x0) / (x1 - x0)))) for p, q in zip(a, b)) for x in range(w)]); return im.resize((w, h))
def bat(size):
    """The app icon's racket without its dark border, size high."""
    p = icon(round(size / .80)); k = p.width; return p.crop((round(k * .17), round(k * .10), round(k * .87), round(k * .90)))
def halo(im, x, y, r, k):
    l = Image.new('L', im.size); ImageDraw.Draw(l).ellipse((x - r, y - r, x + r, y + r), fill=int(255 * k)); im.paste((168, 85, 247), (0, 0), l.filter(ImageFilter.GaussianBlur(r * .5)))
def edge(im):
    w, h = im.size; d = ImageDraw.Draw(im); d.rectangle((0, h - 34, w, h), fill=PINK); d.rectangle((0, h - 46, w, h - 34), fill=WHITE)
def name():
    """Bat and name."""
    w, h = 2048, 632; im = ground(w, h, NIGHT, VIOLET, 420, 1500); d = ImageDraw.Draw(im)
    for i, c in enumerate([(146, 84, 250), (163, 108, 255)]): x = 1760 + i * 110; d.polygon([(x + 190, 0), (x + 250, 0), (x + 60, h), (x, h)], fill=c)
    edge(im); p = bat(560); screen(im, p, 70, 8)
    d.text((1265, 300), 'TRAINORO', font=F(318, False, 80, 800), fill=WHITE, anchor='mm'); return im
def web():
    """The address, with a ball that bounces along."""
    w, h = 2048, 632; im = ground(w, h, VIOLET, NIGHT, 700, 2000); edge(im)
    d = ImageDraw.Draw(im); pts = [(1500 + t * 4.1, 540 - abs(math.sin(math.pi * (.5 + t / 100))) * 380) for t in range(0, 101)]
    for i in range(0, 86, 8): x, y = pts[i]; r = 7 + i * .16; d.ellipse((x - r, y - r, x + r, y + r), fill=(196, 160, 255))
    x, y = pts[-1]; halo(im, x, y, 130, .8); d = ImageDraw.Draw(im); d.ellipse((x - 66, y - 66, x + 66, y + 66), fill=WHITE); d.ellipse((x - 42, y - 48, x + 2, y - 8), fill=(240, 232, 255))
    d.text((90, 300), 'trainoro.com', font=F(258, False, 88, 800), fill=WHITE, anchor='lm'); return im
def shirt():
    w, h = 1536, 512; im = Image.new('L', (w, h)); b = Image.new('L', (512, 512)); d = ImageDraw.Draw(b)
    d.rounded_rectangle((222, 300, 290, 486), 20, fill=255); d.polygon([(150, 290), (362, 290), (290, 372), (222, 372)], fill=255); d.ellipse((96, 20, 416, 330), fill=255)
    d.line((110, 300, 402, 300), fill=0, width=16); b = b.rotate(-32, resample=Image.BICUBIC, center=(256, 256)); d = ImageDraw.Draw(b)
    d.ellipse((352, 100, 492, 240), fill=0); d.ellipse((372, 120, 472, 220), fill=255)
    im.paste(b.resize((440, 440), L), (-6, 36)); f = F(300, False, 100, 800); k = 1010 / f.getlength('Trainoro'); ImageDraw.Draw(im).text((456, 262), 'Trainoro', font=F(300 * k, False, 100, 800), fill=255, anchor='lm'); return im
def powered():
    """A violet pill: bat, 'powered by', Trainoro. Drawn four times as large as it is packed."""
    h = 288; a, b = F(128, False, 100, 500), F(158, False, 100, 800); x0 = 268; x1 = x0 + a.getlength('powered by') + 40; w = round(x1 + b.getlength('Trainoro') + 110)
    im = ground(w, h, NIGHT, VIOLET, 260, w * .8); screen(im, bat(232), 62, 26); d = ImageDraw.Draw(im)
    d.text((x0, 190), 'powered by', font=a, fill=(226, 210, 255), anchor='ls'); d.text((x1, 190), 'Trainoro', font=b, fill=WHITE, anchor='ls')
    m = Image.new('L', (w, h)); ImageDraw.Draw(m).rounded_rectangle((0, 0, w - 1, h - 1), h // 2, fill=255); im.putalpha(m)
    ImageDraw.Draw(im).rounded_rectangle((3, 3, w - 4, h - 4), h // 2, outline=(206, 178, 255, 255), width=10); return im
if __name__ == '__main__':
    s = Image.new('RGB', (1024, 512)); s.paste(name().resize((1024, 256), L), (0, 0)); s.paste(web().resize((1024, 256), L), (0, 256)); s.save(OUT + 'TrainoroBarrier.png')
    shirt().resize((384, 128), L).save(OUT + 'TrainoroShirt.png'); powered().save(HERE + 'powered_by.png')
