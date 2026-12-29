"""Draws the names flat onto the pictures; with --final also the comparisons and the overview sheet."""
import json, os, sys
from PIL import Image, ImageDraw, ImageFont
B = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'); FIN = '--final' in sys.argv; D = os.path.join(B, 'renders' if FIN else 'work'); F = lambda s: ImageFont.truetype(os.path.join(B, 'work/font.ttf'), int(s))
NAVY, GREY, ORANGE = (16, 34, 78), (74, 82, 96), (244, 121, 32)
for n in ('6_cars', '7_objects', '8_family'):
    p, j = f'{D}/{n}.png', f'{B}/work/{n}.json'
    if not os.path.exists(p) or not os.path.exists(j): continue
    im = Image.open(p).convert('RGB')
    if os.path.exists(p + '.done') and os.path.getmtime(p + '.done') >= os.path.getmtime(p): continue
    d = ImageDraw.Draw(im); k = im.width / 1920
    for name, sub, x, y in json.load(open(j)):
        X, Y = x * im.width, (1 - y) * im.height; d.text((X, Y), name, NAVY, F(34 * k), 'ma')
        if sub: d.text((X, Y + 42 * k), sub, GREY, F(24 * k), 'ma')
    im.save(p); open(p + '.done', 'w').close()
if FIN:
    R = os.path.join(B, '../../..'); W, H, T = 1600, 900, 86; WHITE = (250, 249, 246)
    for n, today, note in (('2_first', 'Captures/art021_park_wide.png', 'TODAY (picture from before the last graphics update)'), ('4_inside', 'ArtSource/StorePage/captures/hall.png', 'TODAY (Crown Bay hall)')):
        o = Image.new('RGB', (W * 2 + 60, H + T + 20), WHITE); d = ImageDraw.Draw(o)
        for i, (p, t) in enumerate(((os.path.join(R, today), note), (f'{D}/{n}.png', 'PROPOSAL'))):
            m = Image.open(p).convert('RGB'); s = max(W / m.width, H / m.height); m = m.resize((round(m.width * s), round(m.height * s)), Image.LANCZOS); x, y = (m.width - W) // 2, (m.height - H) // 2
            o.paste(m.crop((x, y, x + W, y + H)), (20 + i * (W + 20), T)); d.text((24 + i * (W + 20), 22), t, ORANGE if i else NAVY, F(38))
        o.save(f'{D}/compare_{n}.png')
    N = (('1_street', '1  City street'), ('2_first', '2  First hall'), ('3_crown', '3  Crown Bay'), ('4_inside', '4  Inside, from above'), ('5_lounge', '5  Lounge and cafe'), ('6_cars', '6  Cars'), ('7_objects', '7  Objects'), ('8_family', '8  Family of places'))
    w, h, t = 1200, 675, 64; o = Image.new('RGB', (2 * w + 60, 4 * (h + t) + 20), WHITE); d = ImageDraw.Draw(o)
    for i, (n, s) in enumerate(N): x, y = 20 + i % 2 * (w + 20), i // 2 * (h + t); d.text((x + 4, y + 16), s, NAVY, F(32)); o.paste(Image.open(f'{D}/{n}.png').convert('RGB').resize((w, h), Image.LANCZOS), (x, y + t))
    o.save(f'{D}/overview.png')
