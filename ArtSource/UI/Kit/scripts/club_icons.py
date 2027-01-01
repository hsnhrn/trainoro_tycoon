"""UI-022: icons of the CLUB window, in the line style of the kit (white, 128 px, round ends). Own work.
   python3 club_icons.py OUT_DIR"""
import math, sys
from PIL import Image, ImageDraw
K = 8; N = 128; W = 8  # drawn 8x larger, line width in icon pixels

class Pen:
    def __init__(s): s.im = Image.new('L', (N*K, N*K), 0); s.d = ImageDraw.Draw(s.im)
    def dot(s, x, y, r, v=255): s.d.ellipse([(x-r)*K, (y-r)*K, (x+r)*K, (y+r)*K], fill=v)
    def line(s, *p, w=W):
        for a, b in zip(p, p[1:]):
            n = max(2, int(math.dist(a, b)*3))
            for i in range(n+1): s.dot(a[0]+(b[0]-a[0])*i/n, a[1]+(b[1]-a[1])*i/n, w/2)
    def arc(s, x, y, r, a, b, w=W): s.line(*[(x+r*math.cos(math.radians(a+(b-a)*i/48)), y+r*math.sin(math.radians(a+(b-a)*i/48))) for i in range(49)], w=w)
    def fill(s, *p): s.d.polygon([(x*K, y*K) for x, y in p], fill=255)
    def save(s, path):
        a = s.im.resize((N, N), Image.LANCZOS); im = Image.new('RGBA', (N, N), (255, 255, 255, 0)); im.putalpha(a); im.save(path)

def face(kind):
    p = Pen(); p.arc(64, 64, 46, 0, 360); p.dot(48, 54, 6.5); p.dot(80, 54, 6.5)
    if kind == 'good': p.arc(64, 64, 24, 20, 160)
    elif kind == 'ok': p.line((46, 82), (82, 82))
    else: p.arc(64, 96, 22, 212, 328)
    return p
def energy():
    p = Pen(); p.line((72, 16), (34, 70), (62, 70), (56, 112), (94, 56), (66, 56), (72, 16)); return p
def youth():  # a seedling
    p = Pen(); p.line((64, 112), (64, 62)); p.line((40, 112), (88, 112))
    p.line((64, 76), (44, 74), (28, 60), (24, 38), (46, 40), (60, 54), (64, 76)); p.line((64, 62), (70, 40), (84, 26), (106, 22), (102, 44), (88, 58), (64, 62)); return p
def transfer():
    p = Pen(); p.line((20, 46), (106, 46)); p.line((84, 24), (106, 46), (84, 68)); p.line((108, 84), (22, 84)); p.line((44, 62+40), (22, 84), (44, 66)); return p
def chart():
    p = Pen(); p.line((20, 18), (20, 108), (110, 108)); p.line((36, 84), (56, 58), (74, 72), (104, 32)); p.line((84, 30), (104, 32), (102, 52)); return p
def medal():
    p = Pen(); p.arc(64, 82, 28, 0, 360); p.line((50, 54), (32, 18), (56, 18), (66, 42)); p.line((78, 54), (96, 18), (72, 18), (62, 38))
    p.fill(*[(64+(13 if i % 2 == 0 else 5.5)*math.sin(i*math.pi/5), 82-(13 if i % 2 == 0 else 5.5)*math.cos(i*math.pi/5)) for i in range(10)]); return p

for name, pen in dict(mood_good=face('good'), mood_ok=face('ok'), mood_bad=face('bad'), energy=energy(), youth=youth(), transfer=transfer(), chart=chart(), medal=medal()).items():
    pen.save(f'{sys.argv[1]}/icon_{name}.png')
