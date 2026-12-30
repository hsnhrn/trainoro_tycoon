"""CITY-001 step 3: the light neighbour buildings round the clubs (at most 800 triangles each, one palette material).
blender -b --factory-startup -P export_buildings.py -- [--write] [names...]   (without --write: only a picture)
Front along -Y, origin in the middle of the footprint on the ground."""
import sys, os; sys.path.insert(0, os.path.dirname(__file__))
from gamekit import *
import gamekit
V3 = lambda L, z: [Vector((x, y, z)) for x, y in L]
def plan(w, d, r, k=5, at=(0, 0)): return rrect(at[0] - w / 2, at[1] - d / 2, at[0] + w / 2, at[1] + d / 2, r, k)
def body(m, L, z0, z1, cell): m.loft([V3(L, z0), V3(L, z1)], cell, caps=(False, False), out=False)
def plinth(m, L, h=.25): m.loft([V3(inset(L, -.04), 0), V3(inset(L, -.04), h), V3(L, h)], 'charcoal', caps=(False, False), out=False)
def lid(m, L, z, out=.55, h=.5, rise=.45, line='orange', top='green'):
    """Overhanging roof: coloured line, round white rim, domed top."""
    O = inset(L, -out); m.loft([V3(inset(L, .1), z), V3(inset(O, .10), z)], 'shell', caps=(False, False), out=False)
    m.loft([V3(inset(O, .10), z), V3(inset(O, .06), z - .07), V3(inset(O, .0), z)], line, caps=(False, False), out=False)
    m.loft([V3(O, z), V3(inset(O, -.07), z + h * .45), V3(inset(O, .10), z + h * .95), V3(inset(O, .42), z + h * .92)], 'white', caps=(False, False), out=False)
    c = sum((Vector(p) for p in O), Vector((0, 0))) / len(O); T = inset(O, .40)
    m.loft([[Vector((c.x + (x - c.x) * s, c.y + (y - c.y) * s, z + h * .85 + rise * (1 - s * s))) for x, y in T] for s in (1, .66, .3)], top, caps=(False, True), out=False)
def pane(m, x0, x1, z0, z1, y, r=.25, frame='white', cell='glass', w=.1, k=4):
    """A rounded window on a front face (towards -Y)."""
    o = rrect(x0, z0, x1, z1, r, k); m.slab(inset(o, w * .6), y - .02, 0, cell, side=False, back=False)
    f = inset(o, w); n = len(o); v = [(a, y - .09, b) for a, b in o] + [(a, y - .09, b) for a, b in f] + [(a, y + .02, b) for a, b in o]
    m.add(v, [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)], frame, 'City', (0, -1, 0)); m.add(v, [(i, (i + 1) % n, 2 * n + (i + 1) % n, 2 * n + i) for i in range(n)], frame)
def door(m, x, y, acc, w=1.1, h=2.35):
    """The round ring of colour with the door in it."""
    o = [(x + w / 2 + .18, 0)] + [(x + a, b) for a, b in rrect(-w / 2 - .18, 0, w / 2 + .18, h + .18, (0, .6, .6, 0), 5)[1:-1]] + [(x - w / 2 - .18, 0)]
    m.frame(o, (y - .55, y + .05), .18, acc, closed=False); m.slab(inset(o, .15, False), y - .05, 0, 'wood', side=False, back=False)
    m.box((.05, .05, .8), (x + w / 2 - .16, y - .1, 1.1), 'metal', bottom=False)
def house_a(acc, name):
    """Pebble cottage: one floor, timber front, planted roof like the club's."""
    m = Model(name); L = plan(9, 6.6, 1.9, 5); plinth(m, L); body(m, L, .25, 3.0, lambda i, j: 'wood' if j == 19 else 'white'); lid(m, L, 3.0, .6, .55, .7, acc)
    f = -3.3; pane(m, -2.5, .5, .55, 2.55, f); door(m, 1.6, f, acc);
    for s in (-1, 1): side_pane(m, s * 4.5, -1.0, 1.0, .9, 2.4, s)
    chimney(m, 2.4, 1.2, 3.6, acc); return m
def side_pane(m, x, y0, y1, z0, z1, s):
    m.add([(x + s * .02, y0, z0), (x + s * .02, y1, z0), (x + s * .02, y1, z1), (x + s * .02, y0, z1)], [(0, 1, 2, 3)], 'glass', 'City', (s, 0, 0))
    for a, b, c, d in ((y0, y1, z0 - .1, z0), (y0, y1, z1, z1 + .1), (y0 - .1, y0, z0 - .1, z1 + .1), (y1, y1 + .1, z0 - .1, z1 + .1)): m.box((.1, b - a, d - c), (x + s * .02, (a + b) / 2, (c + d) / 2), 'white')
def chimney(m, x, y, z, acc): m.cyl(.24, 1.3, (x, y, z + .5), 'white', seg=8); m.cyl(.27, .1, (x, y, z + 1.0), acc, seg=8, caps=(False, False))
def arch(w, h, r, k=6): return [(w / 2, 0)] + rrect(-w / 2, 0, w / 2, h, (0, r, r, 0), k)[1:-1] + [(-w / 2, 0)]
def barrel(m, x, w, h, r, y0, y1, cell, front, k=6, thick=.28):
    """A tunnel shell along Y with a set-back front and back wall."""
    o = [(x + a, b) for a, b in arch(w, h, r, k)]; m.frame(o, (y0, y1), thick, cell, closed=False)
    i = inset(o, thick * .9, False); m.slab(i, y0 + .45, y1 - .3, front, side=False)
def house_b(acc, name):
    """Two barrels side by side, the smaller one in the accent colour."""
    m = Model(name); barrel(m, 1.5, 5.6, 5.3, 2.5, -3.3, 3.3, 'white', 'wood', 7); barrel(m, -2.9, 3.4, 3.4, 1.5, -2.7, 2.7, acc, 'glass', 6)
    f = -2.85; pane(m, .1, 3.0, 2.95, 4.55, f, .5); pane(m, 1.6, 3.6, .7, 2.3, f, .3); door(m, .2, f, acc)
    for z in (1.1, 2.15): m.box((2.7, .06, .06), (-2.9, -2.3, z), 'white')
    for x in (-3.6, -2.9, -2.2): m.box((.06, .06, 3.0), (x, -2.3, 1.5), 'white', bottom=False)
    m.disc(.75, (1.5, 2.9, 3.6), (0, 1, 0), 'glass', 12); m.box((2.6, .5, .5), (3.0, -3.75, .25), 'shell', bottom=False); m.box((2.4, .34, .3), (3.0, -3.75, .6), 'green', bottom=False, bevel=.1); return m
def house_c(acc, name):
    """A timber ground floor with a white pod lying across it and a planted terrace."""
    m = Model(name); L = plan(8.4, 6.0, .9, 3); plinth(m, L); body(m, L, .25, 2.8, 'wood'); m.loft([V3(inset(L, -.15), 2.8), V3(inset(L, -.2), 2.95), V3(inset(L, -.15), 3.1), V3(inset(L, .1), 3.1)], 'white', caps=(True, False)); m.add(V3(inset(L, .1), 3.05), [tuple(range(len(L)))], 'green', out=(0, 0, 1))
    o = rrect(-1.9, 2.95, 4.7, 6.1, 1.05, 4); m.frame(o, (-3.9, 2.6), .25, 'white', chamfer=.0); m.slab(inset(o, .22), -3.45, 2.3, 'glass', side=False)
    m.frame(inset(o, .25), (-3.75, -3.6), .09, acc)
    for x in (.3, 2.5): m.box((.07, .07, 2.6), (x, -3.47, 4.52), 'white')
    f = -3.0; door(m, -2.6, f, acc); pane(m, -.9, 3.2, .7, 2.3, f, .3); chimney(m, -2.6, 1.4, 3.0, acc)
    for k in range(2): m.add(*blob((-3.4 + k * 1.0, .2 + .5 * (k % 2), 3.3), .6, .45, 6), 'green')
    return m
def blob(c, r, h, n=7):
    v = [Vector(c) + Vector((r * q * math.cos(TAU * i / n + z), r * q * math.sin(TAU * i / n + z), h * z)) for q, z in ((.85, -.5), (1, .1), (.6, .8)) for i in range(n)]
    return v, [(k * n + i, k * n + (i + 1) % n, (k + 1) * n + (i + 1) % n, (k + 1) * n + i) for k in range(2) for i in range(n)] + [tuple(range(n)), tuple(2 * n + i for i in range(n))]
def barn():
    """The farm's round barn, 10 x 16 m, 7 m to the eaves of the old one: a white shell over timber ends, with a silo."""
    m = Model('Barn_Round'); o = arch(10, 7.6, 4.6, 8); m.frame(o, (-8, 8), .35, 'white', closed=False); i = inset(o, .3, False); m.slab(i, -7.3, 7.3, 'wood', side=False)
    for y in (-8.06, 8.06): m.frame(inset(o, .06, False), (y - .06, y + .06), .16, 'orange', closed=False)
    g = [(a, b) for a, b in arch(4.6, 4.4, 1.6, 5)]; m.frame(g, (-7.55, -7.25), .22, 'white', closed=False); m.slab(inset(g, .2, False), -7.4, 0, 'charcoal', side=False, back=False); m.box((.08, .08, 4.1), (0, -7.45, 2.05), 'white', bottom=False)
    m.disc(.85, (0, -7.34, 5.9), (0, -1, 0), 'glass', 14); m.disc(1.0, (0, -7.36, 5.9), (0, -1, 0), 'white', 14, .85); m.disc(1.2, (0, 7.34, 4.6), (0, 1, 0), 'glass', 14)
    m.cyl(1.7, 7.4, (-7.3, 3.5, 3.7), 'shell', seg=12, caps=(False, False)); m.cyl(1.74, .3, (-7.3, 3.5, 6.6), 'orange', seg=12, caps=(False, False)); m.loft([[Vector((-7.3 + 1.7 * q * math.cos(TAU * k / 12), 3.5 + 1.7 * q * math.sin(TAU * k / 12), 7.4 + z)) for k in range(12)] for q, z in ((1, 0), (.86, .6), (.5, 1.05), (.05, 1.2))], 'white', caps=(False, True), out=False)
    return m
def greenhouse():
    """A glass dome with white ribs."""
    m = Model('Greenhouse_Dome'); R, n = 4.0, 12; pr = [(1, .35), (.97, 1.3), (.80, 2.5), (.50, 3.4), (.12, 3.8)]
    ring = lambda q, z, e=0: [Vector(((R * q + e) * math.cos(TAU * k / n), (R * q + e) * math.sin(TAU * k / n), z)) for k in range(n)]
    m.loft([ring(q, z) for q, z in pr], lambda i, j: 'sky' if (i + j) % 3 else 'mint', caps=(False, True), out=False); m.cyl(R * 1.03, .36, (0, 0, .18), 'white', seg=n)
    for k in range(0, n, 2): a = TAU * k / n; m.tube([(math.cos(a) * (R * q + .02), math.sin(a) * (R * q + .02), z) for q, z in pr], .06, 'white', seg=4, caps=False)
    m.tube(ring(.97, 1.3, .02), .05, 'white', seg=4, closed=True); m.tube(ring(.80, 2.5, .02), .05, 'white', seg=4, closed=True); m.cyl(.55, .2, (0, 0, 3.85), 'orange', seg=10)
    m.frame([(.75, 0), (.75, 1.7), (.45, 2.15), (-.45, 2.15), (-.75, 1.7), (-.75, 0)], (-4.35, -3.6), .14, 'orange', closed=False); m.slab([(.65, 0), (.65, 1.7), (.4, 2.05), (-.4, 2.05), (-.65, 1.7), (-.65, 0)], -4.2, 0, 'glass', side=False, back=False); return m
def chapel():
    """Village chapel, 10 x 20 m: three white shells one behind the other, each higher than the last, and a slim tower with a ball."""
    m = Model('Chapel_Shells')
    def shell(w, h, y0, y1, th=.4, k=7):
        def half(t): return w / 2 * (1 - t ** 2.2), h * t # a pointed, curved arch
        o = [half(i / k) for i in range(k + 1)]; o = o + [(-a, b) for a, b in o[-2::-1]]; m.frame(o, (y0, y1), th, 'white', closed=False); return o
    for w, h, y0, y1, fr in ((7.6, 6.6, -10, -4.6, 1), (8.8, 8.4, -5.0, 2.2, 0), (10, 10.6, 1.8, 10, 0)):
        o = shell(w, h, y0, y1); i = inset(o, .34, False); m.slab(i, y0 + (.7 if fr else .25), 0, 'glass' if not fr else 'wood', side=False, back=False)
        if y1 == 10: m.add([(a, y1 - .4, b) for a, b in i], [tuple(range(len(i)))], 'wood', out=(0, 1, 0))
    door(m, 0, -9.3, 'orange', 1.6, 2.7); m.disc(.8, (0, -9.33, 4.4), (0, -1, 0), 'glowO', 12); m.disc(.95, (0, -9.35, 4.4), (0, -1, 0), 'white', 12, .8)
    t = [(1.0, 0), (.85, 6), (.62, 12), (.42, 16.5)]; m.loft([[Vector((-6.6 + r * math.cos(TAU * j / 10 + i * .25), -7 + r * math.sin(TAU * j / 10 + i * .25), z)) for j in range(10)] for i, (r, z) in enumerate(t)], 'white', caps=(False, True), out=False)
    m.loft([[Vector((-6.6 + .8 * math.sin(p) * math.cos(TAU * j / 10), -7 + .8 * math.sin(p) * math.sin(TAU * j / 10), 17.1 - .8 * math.cos(p))) for j in range(10)] for p in (.25, .8, 1.4, 2.0, 2.6, 3.0)], 'orange', caps=(True, True), out=None); return m
# ---- the town (step 3): street buildings 7.2 m wide and 9 m deep (pitch 8 m), a market stall, a big bat, a monorail train
def loop(m, x, w, z0, z1, y0, y1, cell, r=1.0, th=.32, k=4, glass='glass', bars=2, back=True):
    """A tube with rounded corners lying front to back, glass set back at both ends."""
    o = rrect(x - w / 2, z0, x + w / 2, z1, r, k); m.frame(o, (y0, y1), th, cell); i = inset(o, th * .85); m.slab(i, y0 + .55, y1 - .4, glass, side=False, back=back)
    for b in range(1, bars + 1): m.box((.08, .08, z1 - z0 - th * 1.7), (x - w / 2 + w * b / (bars + 1), y0 + .5, (z0 + z1) / 2), 'white', bottom=False)
def strip(m, x, w, z, y0, y1): m.box((w, y1 - y0, .3), (x, (y0 + y1) / 2, z + .12), 'green', bottom=False, bevel=.14)
def awning(m, x0, x1, y, z, acc):
    """A curved canopy over the shop window."""
    p = [(0, .35), (.55, .32), (1.0, .16), (1.3, -.08)]; v = [(x, y - a, z + b) for x in (x0, x1) for a, b in p] + [(x, y - a, z + b - .08) for x in (x0, x1) for a, b in p]; n = 4
    m.add(v, [(i, i + 1, n + i + 1, n + i) for i in range(3)] + [(8 + i, 9 + i, 8 + n + i + 1, 8 + n + i) for i in range(3)] + [(3, 7, 15, 11)] + [(i, i + 1, 9 + i, 8 + i) for i in range(3)] + [(4 + i, 5 + i, 13 + i, 12 + i) for i in range(3)] + [(0, 4, 12, 8)], acc)
def shop(acc, name, tube=None):
    """Shop below, flat above: a white tube with a second, coloured one pushed out over the pavement."""
    m = Model(name); loop(m, 0, 7.2, 0, 3.7, -4.5, 4.5, 'white', .6, .34, 3, 'glass', 0); loop(m, -.5, 6.0, 3.7, 7.0, -5.1, 3.6, tube or acc, 1.1, .32, 4, 'sky', 2); strip(m, -.5, 3.4, 7.0, -4.2, 2.8)
    awning(m, -3.0, .9, -4.45, 2.75, acc); f = -3.95; door(m, 2.3, f, 'white', 1.2, 2.3); m.box((3.6, .5, .5), (-1.0, -4.15, .5), 'wood', bottom=False); m.disc(.5, (2.3, -4.9, 3.15), (0, -1, 0), 'glowO' if acc == 'orange' else 'glow', 10); return m
def stack(acc, name):
    """Three shifted tubes, a planted roof on every step."""
    m = Model(name); loop(m, 0, 7.2, 0, 3.5, -4.5, 4.5, 'shell', .6, .34, 3, 'glass', 2); loop(m, .55, 6.2, 3.5, 6.4, -4.9, 4.0, 'white', 1.1, .3, 4, 'sky', 3); loop(m, -.7, 5.4, 6.4, 9.1, -3.6, 4.3, acc, 1.1, .3, 4, 'sky', 2)
    strip(m, -.7, 3.0, 9.1, -2.8, 3.4); strip(m, 2.6, 1.0, 6.4, -3.9, 3.0); m.box((4.4, .4, .3), (-.7, -4.2, 6.5), 'green', bottom=False, bevel=.12); door(m, -2.2, -3.95, acc, 1.2, 2.3); return m
def round_house(acc, name):
    """A round-cornered block, white bands and glass in turn, with a roof garden."""
    m = Model(name); L = plan(7.2, 8.6, 2.4, 4); O = inset(L, -.45); plinth(m, inset(L, .15), .3); z = .3
    for i, h in enumerate((2.9, 2.5, 2.5)):
        q = inset(L, .15 + .1 * i); body(m, q, z, z + h, 'wood' if i == 0 else 'sky'); z += h; e = O if i < 2 else inset(O, .15); c = acc if i == 1 else 'white'
        m.loft([V3(inset(e, .95), z - .02), V3(inset(e, .05), z - .02), V3(e, z + .2), V3(inset(e, .05), z + .42), V3(inset(e, .95), z + .42)], c, caps=(False, i == 2), out=False); z += .4
    m.loft([V3(inset(O, .8), z), V3(inset(O, 1.1), z + .3)], 'green', caps=(False, True), out=False); f = -4.15; pane(m, -2.0, .4, .6, 2.6, f, .3); door(m, 1.5, f, acc, 1.2, 2.3); return m
def stall(acc, name):
    """Market stall: a wooden counter with round ends under a curved sail on two slim posts."""
    m = Model(name); m.loft([V3(plan(2.3, .9, .4, 3), 0), V3(plan(2.4, 1.0, .45, 3), .9)], 'wood', caps=(False, False), out=False); m.loft([V3(plan(2.5, 1.1, .5, 3), .9), V3(plan(2.5, 1.1, .5, 3), 1.0)], 'white', out=False)
    n = 6; P = lambda t, y, d: Vector((-1.5 + 3.0 * t, y, 2.35 + .45 * math.sin(math.pi * t) + .12 * (y < 0) + d)); ys = (-1.05, 1.05)
    v = [P(i / n, y, d) for d in (0, -.09) for y in ys for i in range(n + 1)]; k = n + 1; m.add(v, [(i, i + 1, k + i + 1, k + i) for i in range(n)] + [(2 * k + i, 2 * k + i + 1, 3 * k + i + 1, 3 * k + i) for i in range(n)] + [(i, i + 1, 2 * k + i + 1, 2 * k + i) for i in range(n)] + [(k + i, k + i + 1, 3 * k + i + 1, 3 * k + i) for i in range(n)] + [(0, k, 3 * k, 2 * k), (n, k + n, 3 * k + n, 2 * k + n)], acc)
    for x in (-1.2, 1.2): m.tube([(x, .55, 0), (x, .7, 1.4), (x * 1.02, .2, 2.5)], .05, 'white', seg=5, caps=False)
    for i, c in enumerate(('orange', 'green', 'gold')): m.box((.55, .5, .16), (-.7 + i * .7, 0, 1.08), c, bottom=False, bevel=.06)
    return m
def big_bat():
    """The square's landmark: a 5 m bat with a ball on a round dark plinth, as in the first picture."""
    m = Model('Sculpture_Bat'); m.cyl(2.2, .35, (0, 0, .18), 'charcoal', seg=20); m.cyl(2.24, .06, (0, 0, .30), 'glowO', seg=20, caps=(False, False)); c = (0, 3.9); R = 1.45
    o = [(c[0] + R * math.cos(TAU * i / 22), c[1] + R * 1.06 * math.sin(TAU * i / 22)) for i in range(22)]; m.slab(o, -.12, .12, 'wood'); 
    for y in (-.13, .13): m.add([(a, y, b) for a, b in inset(o, .06) if b > 2.75], [tuple(range(len([1 for a, b in inset(o, .06) if b > 2.75])))], 'orange', out=(0, y, 0))
    m.loft([[Vector((x * w, y * .16, z)) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for w, z in ((.26, .3), (.22, 1.2), (.24, 2.1), (.75, 2.75))], 'peach', out=None)
    B = (1.75, -.3, 4.4); m.loft([[Vector((B[0] + .42 * math.sin(p) * math.cos(TAU * j / 10), B[1] + .42 * math.sin(p) * math.sin(TAU * j / 10), B[2] - .42 * math.cos(p))) for j in range(10)] for p in (.3, .9, 1.57, 2.2, 2.85)], 'white', out=None); m.tube([(1.75, -.3, 4.0), (1.7, -.25, 2), (1.4, -.1, .3)], .04, 'metal', seg=5, caps=False); return m
def monorail():
    """Two sleek coaches on their beam, 22 m, along Y."""
    m = Model('Monorail_Train'); prof = rrect(-1.35, .0, 1.35, 2.7, (.35, .9, .9, .35), 4); c = (0, 1.25)
    def ring(q, y, dz=0): return [Vector((x * q, y, (z - c[1]) * q + c[1] + dz)) for x, z in prof]
    n = len(prof); col = lambda i, j: 'glass' if j in (3, n - 5) or i in (0, 6) and 4 <= j <= n - 6 else 'orange' if j in (n - 1,) else 'white'
    for s in (-1, 1): m.loft([ring(q, s * y, dz) for q, y, dz in ((.45, 11.4, -.55), (.82, 10.6, -.2), (1, 9.3, 0), (1, .35, 0))], lambda i, j: 'glass' if (i == 2 and j in (3, n - 5)) or (i in (0, 1) and 4 <= j <= n - 6) else 'orange' if j == n - 1 else 'white', out=None)
    m.loft([ring(.88, -.4), ring(.88, .4)], 'charcoal', caps=(False, False), out=False)
    for s in (-1, 1):
        for y0, y1 in ((-9.0, -.7), (.7, 9.0)): m.add([(s * 1.37, y0, 1.25), (s * 1.37, y1, 1.25), (s * 1.37, y1, 2.0), (s * 1.37, y0, 2.0)], [(0, 1, 2, 3)], 'glass', out=(s, 0, 0)); m.add([(s * 1.37, y0, .75), (s * 1.37, y1, .75), (s * 1.37, y1, .9), (s * 1.37, y0, .9)], [(0, 1, 2, 3)], 'orange', out=(s, 0, 0))
    return m
# ---- the suburb (step 3): two villas (about 11 x 8 m), a shopping hall 30 x 16 m, an expo dome 18 m across
def villa_pod(acc, name):
    """Timber ground floor with a planted roof, a round glass room on top, a carport under the roof's long end."""
    m = Model(name); L = plan(7.4, 6.4, 1.3, 4, (1.4, 0)); plinth(m, L); body(m, L, .25, 2.9, lambda i, j: 'wood' if j in (15, 14, 13) else 'white'); R = plan(10.8, 7.2, 1.7, 4); T = inset(R, .35)
    m.loft([V3(inset(R, .9), 2.88), V3(inset(R, .1), 2.88), V3(R, 3.05), V3(inset(R, .08), 3.3), V3(T, 3.3)], 'white', caps=(True, False), out=False); m.add(V3(T, 3.28), [tuple(range(len(T)))], 'green', out=(0, 0, 1))
    U = plan(5.2, 4.8, 2.1, 5, (1.8, .3)); body(m, U, 3.28, 5.6, lambda i, j: 'white' if j in (9, 10, 11, 12, 13) else 'sky'); O = inset(U, -.5); m.loft([V3(inset(O, .6), 5.55), V3(inset(O, .06), 5.55), V3(O, 5.72)], acc, caps=(False, False), out=False); m.loft([V3(O, 5.72), V3(inset(O, .1), 6.0), V3(inset(O, .9), 6.15)], 'white', caps=(False, True), out=False)
    for y in (-2.9, 2.9): m.cyl(.1, 2.9, (-4.6, y, 1.45), 'white', seg=6, caps=(False, False))
    f = -3.2; pane(m, 1.7, 4.2, .6, 2.4, f, .3, k=3); door(m, .3, f, acc); m.box((2.0, .5, .5), (3.0, -3.6, .25), 'shell', bottom=False); m.box((1.8, .36, .3), (3.0, -3.6, .6), 'green', bottom=False, bevel=.1); return m
def villa_wave(acc, name):
    """One white sheet that rises from the lawn, runs over the house and curls down as a canopy."""
    m = Model(name); p = [(5.4, 0), (5.5, 1.6), (5.1, 3.6), (3.9, 5.2), (2.0, 5.9), (0, 5.5), (-1.7, 4.3), (-3.2, 3.5), (-4.9, 3.3), (-6.1, 3.7)]; q = [tuple(v) for v in spline(p, 2)]
    m.frame(q, (-4.2, 3.8), .32, 'white', closed=False); i = [v for v in inset(q, .30, False) if v[0] > -4.6]; o = [(5.2, 0)] + i[1:] + [(-4.4, 0)]; m.slab(o, -3.3, 3.2, 'glass', side=False)
    m.frame(q, (-4.32, -4.2), .2, acc, closed=False); m.box((.3, 6.5, 3.0), (-4.35, 0, 1.5), 'wood', bottom=False)
    m.box((9.4, .12, .28), (.4, -3.34, 2.85), 'white', bottom=False); 
    for x in (-1.6, 1.4, 3.6): m.box((.09, .09, 5.2 if x > 0 else 4.2), (x, -3.36, 2.6 if x > 0 else 2.1), 'white', bottom=False)
    door(m, -3.0, -3.3, acc); m.cyl(.09, 3.3, (-5.7, -3.6, 1.7), 'white', seg=6, caps=(False, False)); m.cyl(.09, 3.3, (-5.7, 3.2, 1.7), 'white', seg=6, caps=(False, False)); return m
def mall(acc, name):
    """Shopping hall: a glass oval under a white roof edge that rises and falls, coloured line, skylights."""
    m = Model(name); L = plan(28, 14, 6.2, 5); L = [((1 - t) * L[i][0] + t * L[(i + 1) % len(L)][0], (1 - t) * L[i][1] + t * L[(i + 1) % len(L)][1]) for i in range(len(L)) for t in ((0, .33, .67) if math.dist(L[i], L[(i + 1) % len(L)]) > 8 else (0,))]
    n = len(L); w = lambda k: .7 * math.sin(TAU * 2 * k / n + .8); ring = lambda d, z, a=1.: [Vector((x, y, z + a * w(k))) for k, (x, y) in enumerate(inset(L, d))]
    plinth(m, L, .35); m.loft([V3(L, .35), ring(0, 5.6)], lambda i, j: 'glass' if j % 5 else 'white', caps=(False, False), out=False)
    m.loft([ring(.1, 5.2), ring(-.95, 5.2), ring(-1.1, 5.32)], acc, caps=(False, False), out=False); m.loft([ring(-1.1, 5.32), ring(-1.25, 6.1), ring(-1.0, 7.0), ring(-.4, 7.25), ring(.3, 7.1)], 'white', caps=(False, False), out=False); m.loft([ring(.3, 7.1), ring(3.2, 7.5, .3)], 'light', caps=(False, True), out=False)
    for x, r in ((-7, 1.5), (0, 2.0), (7, 1.5)): m.loft([[Vector((x + r * q * math.cos(TAU * k / 10), r * q * math.sin(TAU * k / 10), 7.4 + z)) for k in range(10)] for q, z in ((1.15, 0), (1.1, .4), (.95, .42))], 'white', caps=(False, False), out=False); m.loft([[Vector((x + r * q * math.cos(TAU * k / 10), r * q * math.sin(TAU * k / 10), 7.4 + z)) for k in range(10)] for q, z in ((.95, .42), (.5, .8))], 'sky', caps=(False, True), out=False)
    f = -7.0; o = [(2.4, 0), (2.4, 2.6), (1.7, 3.9), (0, 4.4), (-1.7, 3.9), (-2.4, 2.6), (-2.4, 0)]; m.frame(o, (f - 1.6, f + .3), .4, acc, closed=False); m.slab(inset(o, .35, False), f - .15, 0, 'sky', side=False, back=False); m.box((.08, .08, 4), (0, f - .2, 2), 'white', bottom=False); return m
def expo():
    """A shell dome with slanting glass slots over a ring of glass."""
    m = Model('Expo_Dome'); n = 24; pr = [(9.0, 2.6), (8.75, 4.0), (7.7, 5.7), (5.8, 7.1), (3.2, 8.0), (1.2, 8.3)]
    ring = lambda r, z, t=0.: [Vector((r * math.cos(TAU * (k + t) / n), r * math.sin(TAU * (k + t) / n), z)) for k in range(n)]
    m.cyl(8.5, .3, (0, 0, .15), 'charcoal', seg=n); m.loft([ring(8.3, .3), ring(8.3, 2.7)], lambda i, j: 'glass' if j % 3 else 'white', caps=(False, False), out=False); m.loft([ring(8.2, 2.45), ring(9.05, 2.45), ring(9.1, 2.62)], 'orange', caps=(False, False), out=False)
    m.loft([ring(r, z, .55 * i) for i, (r, z) in enumerate(pr)], lambda i, j: 'sky' if j % 4 == 0 and 1 <= i <= 3 else 'white', caps=(False, False), out=False); m.loft([ring(1.35, 8.2), ring(1.3, 8.6), ring(1.0, 8.65)], 'orange', caps=(False, False), out=False); m.add(ring(1.0, 8.6), [tuple(range(n))], 'sky', out=(0, 0, 1))
    o = [(2.0, 0), (2.0, 2.3), (1.4, 3.3), (0, 3.7), (-1.4, 3.3), (-2.0, 2.3), (-2.0, 0)]; m.frame(o, (-10.6, -8.0), .35, 'white', closed=False); m.slab(inset(o, .3, False), -9.0, 0, 'sky', side=False, back=False); return m
# ---- the campus (step 3): terraced teaching blocks 32 x 13 m, a round library, student homes 20 x 9 m, a grandstand 24 m long
def tier(m, L, z0, z1, line, top, out=.7, h=.55):
    '''One storey: glass, underside, coloured line, round white rim, flat top.'''
    O = inset(L, -out); m.loft([V3(L, z0), V3(L, z1)], 'glass', caps=(False, False), out=False); m.loft([V3(inset(L, .05), z1), V3(inset(O, .08), z1), V3(O, z1 + .12)], line, caps=(False, False), out=False)
    m.loft([V3(O, z1 + .12), V3(inset(O, .02), z1 + h * .8), V3(inset(O, .35), z1 + h)], 'white', caps=(False, True) if top == 'white' else (False, False), out=False)
    if top != 'white': m.add(V3(inset(O, .35), z1 + h - .02), [tuple(range(len(O)))], top, out=(0, 0, 1))
def fins(m, xs, y, z0, z1, cell='wood', w=.16):
    for x in xs: m.add([(x - w / 2, y, z0), (x + w / 2, y, z0), (x + w / 2, y, z1), (x - w / 2, y, z1)], [(0, 1, 2, 3)], cell, out=(0, -1, 0))
def shrub(m, x0, x1, y, z, n):
    '''A planted edge: a green ridge that swells and shrinks.'''
    st = [x0 + (x1 - x0) * i / n for i in range(n + 1)]; m.loft([[Vector((x, y + a * (.5 + .1 * math.sin(i * 2.3)), z + b * (.6 + .22 * math.sin(i * 1.9 + 1)))) for a, b in ((-1, 0), (-.7, 1), (.7, 1), (1, 0))] for i, x in enumerate(st)], 'green', closed=False, caps=(False, False), out=None)
def terrace(acc, name, s):
    '''Three storeys, each pushed sideways, with planted edges and timber slats.'''
    m = Model(name); A, B, C = plan(31, 12.4, 3.4, 3), plan(24, 10, 3.0, 3, (-s * 2.4, .9)), plan(14, 8, 2.6, 3, (s * 3.2, 1.5)); plinth(m, A, .3)
    tier(m, A, .3, 3.3, acc, 'light'); tier(m, B, 3.8, 6.4, 'orange' if acc == 'blue' else 'blue', 'light'); tier(m, C, 6.9, 9.0, acc, 'green')
    fins(m, [-11.6 + k * .9 for k in range(27) if k % 9 < 6 and abs(-11.6 + k * .9 - s * 5) > 2], -6.23, .35, 3.3); fins(m, [-s * 2.4 + (-8.4 + k * .9) for k in range(20) if k % 8 < 5], -4.13, 3.85, 6.4)
    shrub(m, -12.2, 12.2, -6.1, 3.8, 12); shrub(m, -s * 2.4 - 8.6, -s * 2.4 + 8.6, -4.2, 6.9, 9); door(m, s * 5, -6.2, acc, 2.0, 2.5); return m
def library():
    '''Three round floors, each pushed off the middle, a glass dome on top.'''
    m = Model('Campus_Library'); ring = lambda r, x, y, n=18: [(x + r * math.cos(TAU * k / n), y + r * math.sin(TAU * k / n)) for k in range(n)]; A = ring(8.2, 0, 0); plinth(m, A, .3)
    tier(m, A, .3, 3.2, 'blue', 'light', .9); tier(m, ring(7.2, .9, .5), 3.7, 6.0, 'orange', 'light', .9); D = ring(4.2, -.6, .9, 12); tier(m, D, 6.5, 7.6, 'blue', 'white', .5, .4)
    m.loft([[Vector((-.6 + 3.4 * q * math.cos(TAU * k / 12), .9 + 3.4 * q * math.sin(TAU * k / 12), 7.95 + z)) for k in range(12)] for q, z in ((1, 0), (.75, .8), (.35, 1.2))], 'sky', caps=(False, True), out=False)
    for k in range(18):
        if k not in (13,): 
            a = TAU * (k + .5) / 18; q = 8.2 * math.cos(math.pi / 18) + .04; c, t = Vector((q * math.cos(a), q * math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0)) * .22; m.add([c - t + Vector((0, 0, .3)), c + t + Vector((0, 0, .3)), c + t + Vector((0, 0, 3.2)), c - t + Vector((0, 0, 3.2))], [(0, 1, 2, 3)], 'wood', out=tuple(c))
    door(m, 0, -8.15, 'orange', 2.0, 2.5); return m
def homes(acc, name):
    '''Student homes: a white round-edged frame, four floors of glass, boxed-out rooms in changing colours.'''
    m = Model(name); o = [(10, 0)] + rrect(-10, 0, 10, 12.4, (0, 2.6, 2.6, 0), 5)[1:-1] + [(-10, 0)]; m.frame(o, (-4.4, 4.4), .4, 'white', closed=False); i = inset(o, .38, False); m.slab(i, -3.6, 3.6, 'glass', side=False)
    for z in (3.1, 6.0, 8.9): m.box((19.2, .9, .22), (0, -3.75, z), 'white', bottom=True); m.box((19.2, .1, .22), (0, 3.65, z), 'white')
    k = 0
    for f, z in enumerate((3.2, 6.1, 9.0)):
        for c in range(5):
            if (c + 2 * f) % 4 != 3 and not (f == 2 and c in (0, 4)): m.box((2.5, 1.3, 2.3), (-7.4 + c * 3.7, -4.2, z + 1.25), (acc, 'white', 'wood', 'shell')[k % 4]); m.slab(rrect(-7.4 + c * 3.7 - .95, z + .45, -7.4 + c * 3.7 + .95, z + 2.1, .3, 2), -4.87, 0, 'sky', side=False, back=False)
            k += 1
    door(m, 0, -3.6, acc, 1.6, 2.4); return m
def stand():
    '''A grandstand: five steps with seats under one curling roof.'''
    m = Model('Grandstand'); 
    for k in range(5): m.box((22, 1.0, .5 + k * .45), (0, -1.8 + k * 1.0, (.5 + k * .45) / 2), 'light', bottom=False); [m.box((4.9, .5, .4), (x, -1.65 + k * 1.0, .5 + k * .45 + .2), ('orange', 'blue', 'white')[(k + j) % 3], bottom=False) for j, x in enumerate((-8.1, -2.7, 2.7, 8.1))]
    p = [tuple(v) for v in spline([(3.4, 0), (3.9, 2.0), (3.5, 4.2), (1.8, 5.4), (-.8, 5.6), (-3.4, 5.1)], 3)]; q = inset(p, .22, False); n = len(p); prof = p + q[::-1]
    m.loft([[Vector((x, a, b)) for a, b in prof] for x in (-12, 12)], 'white', out=None); m.loft([[Vector((x, a * 1 - .0, b + .02)) for a, b in p[-2:]] for x in (-12, 12)], 'orange', closed=False, caps=(False, False), out=None)
    for x in (-11.5, -4, 4, 11.5): m.tube([(x, 2.6, 0), (x, 1.4, 3.0), (x, -.4, 5.45)], .13, 'white', seg=5, caps=False)
    return m
# ---- the city (step 3): two disc towers 34 / 26 m, a leaf-shaped tower 44 m, stacked glass pods 13 m, an oval car park 24 x 20 m
def disc_tower(acc, name, floors, r, flat):
    '''Round glass core, a white ledge round every floor, one ledge in colour, the ledges wander a little.'''
    m = Model(name); n = 14; H = 4.2; R = lambda q, z, k=0: [Vector((q * math.cos(TAU * i / n) + .5 * math.sin(k * 1.1), flat * q * math.sin(TAU * i / n) + .4 * math.cos(k * .9), z)) for i in range(n)]
    m.loft([R(r, .0), R(r, H * floors + .2)], 'glass', caps=(False, False), out=False)
    for k in range(1, floors + 1): z = H * k; o = r + 1.3 + .35 * math.sin(k * .8); m.loft([R(r - 1, z - .1, k), R(o, z - .12, k), R(o, z + .4, k), R(r - 1, z + .5, k)], acc if k == floors - 2 else 'white', caps=(False, k == floors), out=False)
    return m
def leaf_tower():
    '''A leaf of white ribs round dark glass.'''
    m = Model('City_Leaf'); n = 14; H = 44.; N = 7; prof = lambda q: 8.2 * math.sin(math.pi * (.24 + .68 * q)) ** .8; P = lambda a, q, e: Vector(((prof(q) + e) * math.cos(a + q * .5), (prof(q) + e) * math.sin(a + q * .5), H * q))
    m.loft([[P(TAU * i / n, q / N, 0) for i in range(n)] for q in range(N + 1)], lambda i, j: 'glass', caps=(False, True), out=False)
    for i in range(n):
        a = TAU * i / n; st = [q / N for q in range(N + 1)]; m.loft([[P(a - .07, q, -.15), P(a, q, .55), P(a + .07, q, -.15)] for q in st], 'white', closed=False, caps=(False, False), out=False)
    for q in (.36, .78): m.loft([[P(TAU * i / n, q + d, .3) for i in range(n)] for d in (0, .012)], 'orange', caps=(False, False), out=False)
    return m
def pods():
    '''Four round-edged glass boxes, stacked askew, plants on their ledges.'''
    m = Model('City_Pods')
    for (x, y, w, z, h, c) in ((0, 0, 14, 0, 3.6, 'white'), (-1.6, -.6, 12, 3.5, 3.3, 'orange'), (1.8, .2, 12.5, 6.7, 3.3, 'white'), (-.6, -.4, 9.5, 9.9, 3.2, 'blue')):
        o = rrect(x - w / 2, z, x + w / 2, z + h, 1.25, 3); m.frame(o, (y - 5, y + 4.6), .32, c); m.slab(inset(o, .30), y - 4.6, y + 4.2, 'glass', side=False)
    shrub(m, -7 + .8, -4.4, -4.2, 3.5, 3); shrub(m, 4.8, 7.2, -3.8, 6.75, 3); m.add([(-4, -4.4, 13.12), (3, -4.4, 13.12), (3, 3.4, 13.12), (-4, 3.4, 13.12)], [(0, 1, 2, 3)], 'green', out=(0, 0, 1)); door(m, 2.0, -4.6, 'orange', 1.8, 2.5); return m
def garage():
    '''Oval car park: three decks with white parapets and slim upright slats.'''
    m = Model('City_Garage'); L = plan(24, 20, 7, 4); n = len(L); m.add(V3(inset(L, .2), .03), [tuple(range(n))], 'charcoal', out=(0, 0, 1))
    for z, c in ((3, 'white'), (6, 'blue'), (9, 'white')): m.loft([V3(inset(L, 2.5), z - .3), V3(L, z - .3), V3(L, z + .9), V3(inset(L, .2), z + .9), V3(inset(L, .2), z)], c, caps=(False, False), out=False); m.add(V3(inset(L, .2), z), [tuple(range(n))], 'charcoal', out=(0, 0, 1))
    m.loft([V3(inset(L, 5), .0), V3(inset(L, 5), 8.8)], 'dark', caps=(False, False), out=False); P = inset(L, .9)
    for i in range(0, n, 2): m.cyl(.22, 9, (P[i][0], P[i][1], 4.5), 'white', seg=5, caps=(False, False))
    return m
# ---- step 4: Crown Bay
def leaf(name, H, acc, turn, wide=1.):
    """The tall leaf tower: white ribs winding round dark glass, two rings of colour."""
    m = Model(name); n = 16; N = 7; prof = lambda q: 9.2 * wide * math.sin(math.pi * (.24 + .70 * q)) ** .8; P = lambda a, q, e: Vector(((prof(q) + e) * math.cos(a + q * turn), .78 * (prof(q) + e) * math.sin(a + q * turn), H * q))
    m.loft([[P(TAU * i / n, q / N, 0) for i in range(n)] for q in range(N + 1)], lambda i, j: 'glass' if (i * 5 + j) % 7 else 'sky', caps=(False, True), out=False)
    for i in range(n): a = TAU * i / n; m.loft([[P(a - .06, q / N, -.15), P(a, q / N, .6), P(a + .06, q / N, -.15)] for q in range(N + 1)], 'white', closed=False, caps=(False, False), out=False)
    for q in (.30, .72): m.loft([[P(TAU * i / n, q + d, .35) for i in range(n)] for d in (0, .011)], acc, caps=(False, False), out=False)
    return m
def rings():
    """The round tower with a white ledge round every other floor."""
    m = Model('Crown_Rings'); n = 12; k = 10; F = 4.9; R = lambda q, z: [Vector((q * math.cos(TAU * i / n), q * math.sin(TAU * i / n), z)) for i in range(n)]
    m.loft([R(6.8, 0), R(6.8, F * k + .2)], 'glass', caps=(False, False), out=False)
    for i in range(1, k + 1): z = F * i; o = 8.3 - .1 * i + .25 * math.sin(i); m.loft([R(6, z - .1), R(o, z - .1), R(o, z + .4), R(6, z + .5)], 'orange' if i == 7 else 'white', caps=(False, i == k), out=False)
    return m
def hotel(acc, name):
    """A long bent hotel: five glass floors between white wavy balconies that step back, plants on top."""
    m = Model(name); n = 18
    def L(k, o):
        r = []
        for i in range(n):
            a = TAU * i / n; c, s = math.cos(a), math.sin(a); x = (18.5 - .5 * k + o) * abs(c) ** .6 * (1 if c >= 0 else -1); y = (5.6 - .25 * k + o) * abs(s) ** .6 * (1 if s >= 0 else -1); r.append((x, y + .010 * x * x + .55 * math.sin(x * .32 + k * .9) + .3 * k))
        return r
    for k in range(5):
        z = 3.7 * k; m.loft([V3(L(k, -1.0), z), V3(L(k, -1.0), z + 3.5)], 'glass', caps=(False, False), out=False)
        m.loft([V3(L(k, -1.2), z + 3.35), V3(L(k, .15), z + 3.35), V3(L(k, .25), z + 4.25), V3(L(k, .05), z + 4.25)], acc if k == 2 else 'white', caps=(False, False), out=False)
        T = V3(L(k, .1), z + 3.75); m.add(T, [tuple(range(n))], 'green' if k == 4 else 'shell', out=(0, 0, 1))
    return m
def palm():
    """A light palm: bent trunk, eleven feathered fronds."""
    m = Model('Crown_Palm'); H = 6.6; T = lambda t: Vector((.75 * t * t, .12 * math.sin(3 * t), H * t)); s = 5
    m.loft([[T(t) + Vector((q * math.cos(TAU * i / s), q * math.sin(TAU * i / s), 0)) for i in range(s)] for t, q in ((0, .30), (.12, .2), (.5, .155), (1, .13))], 'darkwood', caps=(False, False), out=False)
    top = T(1); n = 7; m.add([top + Vector((.3 * math.cos(TAU * i / 5), .3 * math.sin(TAU * i / 5), -.12)) for i in range(5)] + [top + Vector((0, 0, .32)), top + Vector((0, 0, -.5))], [(i, (i + 1) % 5, 5) for i in range(5)] + [((i + 1) % 5, i, 6) for i in range(5)], 'wood')
    for f in range(11):
        a = TAU * f / 11 + .25 * math.sin(f * 2.3); up = (.95, .45, .75)[f % 3]; R = (2.7, 3.15, 2.95)[f % 3]; d = Vector((math.cos(a), math.sin(a), 0)); w = Vector((-d.y, d.x, 0)); rib = lambda t: top + d * R * (t - .10 * t ** 3) + Vector((0, 0, .1 + up * 1.9 * t - (up * 1.1 + 1.75) * t * t))
        for sd in (-1, 1):
            v = []; q = []
            for i in range(n):
                t = i / n; A, B = rib(t + .03), rib(min(1, t + 1.25 / n)); l = .95 * math.sin(math.pi * (.16 + .74 * t)); tip = rib(min(1.02, t + 1.9 / n)) + w * sd * l + Vector((0, 0, -.42 * l)); b = len(v); v += [A, B, tip]; q.append((b, b + 1, b + 2))
            m.add(v, q, 'green', out=(0, 0, 1)); m.add(v, q, 'green', out=(0, 0, -1))
    return m
def planter(name='Crown_Planter'):
    """Oval bed for a palm: white bowl, line of colour, low plants."""
    m = Model(name); n = 16; E = lambda a, b, z: [Vector((a * math.cos(TAU * i / n), b * math.sin(TAU * i / n), z)) for i in range(n)]
    m.loft([E(1.5, .8, 0), E(1.52, .82, .09)], 'orange', caps=(False, False), out=False); m.loft([E(1.55, .85, .09), E(1.85, 1.1, .52), E(1.7, .97, .56), E(1.62, .9, .42)], 'white', caps=(False, False), out=False)
    m.loft([E(1.62, .9, .42), E(1.3, .72, .74), E(.6, .3, .86)], 'green', caps=(False, True), out=False); return m
def hull(w, y0, y1, n=9):
    """Outline of a boat seen from above, bow at -Y, anticlockwise."""
    f = lambda t: w * min(1, (t / .55) ** .7) * (1 - .14 * max(0, t - .6)); R = [(f(i / n), y0 + (y1 - y0) * i / n) for i in range(n + 1)]; return R + [(-x, y) for x, y in R[::-1] if x > 1e-6]
def boat(c, seat, name):
    """Low electric launch."""
    m = Model(name); L = hull(1.35, -4.6, 3.6); m.loft([V3(inset(L, .42), -.3), V3(L, .62)], c, caps=(False, False), out=False); m.loft([V3(inset(L, -.05), .55), V3(inset(L, -.05), .72), V3(inset(L, .14), .72), V3(inset(L, .14), .5)], 'white', caps=(False, False), out=False); m.add(V3(inset(L, .12), .52), [tuple(range(len(L)))], 'wood', out=(0, 0, 1))
    m.loft([[Vector((.85 * q * math.cos(TAU * i / 10), -.7 + 1.6 * q * math.sin(TAU * i / 10), z)) for i in range(10)] for q, z in ((1, .5), (.9, .85), (.55, 1.12), (.1, 1.2))], 'glass', caps=(False, True), out=False)
    for y in (1.35, 2.65): m.box((1.8, .6, .38), (0, y, .72), seat, bevel=.1, bottom=False)
    return m
def yacht():
    """A sleek white yacht: hull with a line of colour, two flowing decks of dark glass."""
    m = Model('Crown_Yacht'); L = hull(2.5, -9.5, 7.5, 11); n = len(L); m.loft([V3(inset(L, 1.0), -.4), V3(inset(L, .3), .9)], 'blue', caps=(False, False), out=False); m.loft([V3(inset(L, .3), .9), V3(inset(L, .27), 1.08)], 'orange', caps=(False, False), out=False); m.loft([V3(inset(L, .27), 1.08), V3(L, 2.1), V3(inset(L, .2), 2.15), V3(inset(L, .25), 1.95)], 'white', caps=(False, False), out=False); m.add(V3(inset(L, .22), 1.97), [tuple(range(n))], 'wood', out=(0, 0, 1))
    def deck(w, y0, y1, z, h, lean):
        a = hull(w, y0, y1, 7); k = len(a); b = [(x * .86, y + lean * (1 - (y - y0) / (y1 - y0))) for x, y in a]; g = [(x * .97, y) for x, y in inset(a, .06)]
        m.loft([V3(g, z), V3(b, z + h)], 'glass', caps=(False, False), out=False); o = inset(b, -.32); m.loft([V3(b, z + h - .02), V3(o, z + h), V3(o, z + h + .16), V3(inset(o, .5), z + h + .34)], 'white', caps=(False, True), out=False)
    deck(1.75, -5.2, 5.0, 1.95, 1.35, 1.3); deck(1.25, -2.6, 3.4, 3.6, 1.15, 1.1); m.box((1.7, .07, .3), (0, 1.8, 5.35), 'white'); m.box((.12, .5, .5), (0, 1.8, 5.1), 'white', bottom=False); m.box((2.0, .7, .4), (0, 5.7, 2.15), 'orange', bevel=.1, bottom=False); return m
def parasol(c, name):
    """Cafe table under a parasol with two shell chairs."""
    m = Model(name); m.cyl(.04, 2.7, (0, 0, 1.35), 'white', seg=5, caps=(False, False)); n = 10; R = lambda q, z: [Vector((q * math.cos(TAU * i / n), q * math.sin(TAU * i / n), z)) for i in range(n)]
    m.loft([R(1.5, 2.42), R(.06, 2.92)], c, caps=(False, True), out=False); m.loft([R(1.5, 2.40), R(.06, 2.86)], 'shell', caps=(False, False), out=False); m.parts['City'][1][-n:] = [f[::-1] for f in m.parts['City'][1][-n:]]
    m.loft([R(.45, .70), R(.47, .74)], 'white', caps=(False, True), out=False); m.cyl(.28, .05, (0, 0, .03), 'white', seg=8)
    for a in (.4, 3.4):
        x, y = 1.0 * math.cos(a), 1.0 * math.sin(a); k = 8; S = lambda q, z, e=0: [Vector((x + q * math.cos(a + TAU * i / k), y + q * math.sin(a + TAU * i / k), z + e * max(0, math.cos(TAU * i / k)) ** .7)) for i in range(k)]
        m.loft([S(.16, .02), S(.10, .25), S(.34, .42), S(.38, .52, .38), S(.31, .52, .36), S(.27, .46)], 'white', caps=(False, False), out=False); m.add(S(.28, .47), [tuple(range(k))], c, out=(0, 0, 1))
    return m
def gate():
    """The big ring one walks through on the way in: its foot lies in the ground."""
    m = Model('Crown_Gate'); n = 32; c = 2.7; o = [(3.55 * math.cos(TAU * i / n - TAU / 4), c + 3.55 * math.sin(TAU * i / n - TAU / 4)) for i in range(n)]
    o = [(1.9 + .55, -.1)] + [p for p in o if p[1] > .1] + [(-1.9 - .55, -.1)]; k = len(o)
    m.frame(o, (-1.0, 1.0), .55, 'orange', closed=False, chamfer=.18); q = inset(o, .565, False)
    m.add([(a, y, b) for y in (-.1, .1) for a, b in q], [(i, i + 1, k + i + 1, k + i) for i in range(k - 1)][::-1], 'glow', out=False); f = m.parts['City'][1]; g = m.parts['City'][0]
    for j in range(len(f) - (k - 1), len(f)):
        A, B, C, D = [g[i] for i in f[j]]; nn = (B - A).cross(C - A); mid = (A + C) / 2
        if nn.dot(Vector((0, 0, c)) - mid) < 0: f[j] = f[j][::-1]
    e = inset(o, .24, False); h = inset(o, .33, False)
    for y, s in ((-1.012, -1), (1.012, 1)): m.add([(a, y, b) for a, b in e + h], [(i, i + 1, k + i + 1, k + i) for i in range(k - 1)], 'white', out=(0, s, 0))
    return m
def fountain():
    """Three shallow bowls of water, each above the other, and the big ball on top."""
    m = Model('Crown_Fountain'); n = 17; R = lambda q, z, w=0.: [Vector((q * (1 + w * math.sin(3 * TAU * i / n)) * math.cos(TAU * i / n), q * (1 + w * math.sin(3 * TAU * i / n)) * math.sin(TAU * i / n), z)) for i in range(n)]
    m.loft([R(3.7, 0, .05), R(3.72, .10, .05)], 'glowO', caps=(False, False), out=False); m.loft([R(3.75, .10, .05), R(3.95, .5, .05), R(3.6, .55, .05), R(3.5, .4, .05)], 'white', caps=(False, False), out=False); m.add(R(3.55, .42, .05), [tuple(range(n))], 'sky', out=(0, 0, 1))
    for q, z in ((1.9, 1.0), (1.05, 1.65)): m.loft([R(q * .35, z - .6), R(q * .5, z - .25), R(q, z), R(q * .93, z + .04), R(q * .9, z - .06)], 'white', caps=(False, False), out=False); m.add(R(q * .92, z - .04), [tuple(range(n))], 'sky', out=(0, 0, 1))
    B = 2.55; m.loft([[Vector((.8 * math.sin(p) * math.cos(TAU * j / 14), .8 * math.sin(p) * math.sin(TAU * j / 14), B - .8 * math.cos(p))) for j in range(14)] for p in (.25, .8, 1.35, 1.9, 2.45, 2.95)], lambda i, j: 'orange' if i == 2 else 'white', out=False, caps=(False, True)); return m
def banner(c, name):
    """A tall feather flag on a bent pole."""
    m = Model(name); H = 5.6; P = lambda t: Vector((0 if t < .72 else 1.25 * ((t - .72) / .28) ** 1.8, 0, H * min(t, 1) - (0 if t < .72 else .75 * ((t - .72) / .28) ** 2.6)))
    m.tube([P(i / 8) for i in range(9)], lambda t: .05 - .025 * t, 'white', seg=4); T = [.24 + .76 * i / 8 for i in range(9)]; v = [P(t) for t in T] + [Vector((1.25 + .08 * math.sin(t * 9), .10 * math.sin(t * 7), P(t).z - .45 * (1 - (t - .24) / .76) * .4)) for t in T]
    f = [(i, i + 1, 10 + i, 9 + i) for i in range(8)]; col = ['white' if i in (2,) else c for i in range(8)]; m.add(v, f, col, out=(0, -1, 0)); m.add(v, f, col, out=(0, 1, 0)); m.cyl(.32, .12, (0, 0, .06), 'charcoal', seg=8); return m
ALL = {'House_Pebble': lambda: house_a('orange', 'House_Pebble'), 'House_Pebble_B': lambda: house_a('blue', 'House_Pebble_B'), 'House_Barrel': lambda: house_b('blue', 'House_Barrel'), 'House_Barrel_B': lambda: house_b('orange', 'House_Barrel_B'),
       'House_Pod': lambda: house_c('orange', 'House_Pod'), 'House_Pod_B': lambda: house_c('teal', 'House_Pod_B'), 'Barn_Round': barn, 'Greenhouse_Dome': greenhouse, 'Chapel_Shells': chapel,
       'Town_Shop': lambda: shop('orange', 'Town_Shop'), 'Town_Shop_B': lambda: shop('teal', 'Town_Shop_B', 'white'), 'Town_Stack': lambda: stack('blue', 'Town_Stack'), 'Town_Stack_B': lambda: stack('orange', 'Town_Stack_B'),
       'Town_Round': lambda: round_house('orange', 'Town_Round'), 'Town_Round_B': lambda: round_house('blue', 'Town_Round_B'), 'Market_Stall': lambda: stall('orange', 'Market_Stall'), 'Market_Stall_B': lambda: stall('blue', 'Market_Stall_B'), 'Sculpture_Bat': big_bat, 'Monorail_Train': monorail,
       'Villa_Pod': lambda: villa_pod('blue', 'Villa_Pod'), 'Villa_Pod_B': lambda: villa_pod('orange', 'Villa_Pod_B'), 'Villa_Wave': lambda: villa_wave('orange', 'Villa_Wave'), 'Villa_Wave_B': lambda: villa_wave('blue', 'Villa_Wave_B'), 'Mall_Wave': lambda: mall('orange', 'Mall_Wave'), 'Mall_Wave_B': lambda: mall('blue', 'Mall_Wave_B'), 'Expo_Dome': expo,
       'Campus_Terrace': lambda: terrace('blue', 'Campus_Terrace', 1), 'Campus_Terrace_B': lambda: terrace('orange', 'Campus_Terrace_B', -1), 'Campus_Library': library, 'Student_Homes': lambda: homes('orange', 'Student_Homes'), 'Student_Homes_B': lambda: homes('blue', 'Student_Homes_B'), 'Grandstand': stand,
       'City_Disc': lambda: disc_tower('orange', 'City_Disc', 8, 6.6, 1.0), 'City_Disc_B': lambda: disc_tower('blue', 'City_Disc_B', 6, 7.4, .72), 'City_Leaf': leaf_tower, 'City_Pods': pods, 'City_Garage': garage,
       'Crown_Leaf': lambda: leaf('Crown_Leaf', 62., 'teal', .62), 'Crown_Leaf_B': lambda: leaf('Crown_Leaf_B', 50., 'orange', -.55, .92), 'Crown_Rings': rings, 'Crown_Hotel': lambda: hotel('orange', 'Crown_Hotel'), 'Crown_Hotel_B': lambda: hotel('blue', 'Crown_Hotel_B'),
       'Crown_Palm': palm, 'Crown_Planter': planter, 'Crown_Boat': lambda: boat('blue', 'orange', 'Crown_Boat'), 'Crown_Boat_B': lambda: boat('orange', 'light', 'Crown_Boat_B'), 'Crown_Yacht': yacht,
       'Crown_Parasol': lambda: parasol('teal', 'Crown_Parasol'), 'Crown_Parasol_B': lambda: parasol('orange', 'Crown_Parasol_B'), 'Crown_Gate': gate, 'Crown_Fountain': fountain, 'Crown_Banner': lambda: banner('blue', 'Crown_Banner'), 'Crown_Banner_B': lambda: banner('orange', 'Crown_Banner_B')}
if __name__ == '__main__':
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []; write = '--write' in a; names = [x for x in a if not x.startswith('--')] or list(ALL)
    bpy.ops.wm.read_factory_settings(use_empty=True); made = {}
    for k in names:
        m = ALL[k](); m.build(42); made[k] = m; lo = [min(v[i] for p in m.parts.values() for v in p[0]) for i in range(3)]; hi = [max(v[i] for p in m.parts.values() for v in p[0]) for i in range(3)]
        print(f'MODEL {k}: {m.tris()} triangles, {list(m.parts)}, {[round(x, 2) for x in lo]} .. {[round(x, 2) for x in hi]}' + (' TOO HEAVY' if m.tris() > 800 else ''))
        if write: m.export(os.path.join(MODELS, 'Environment/Sites', k + '.fbx'))
    from sheet import sheet; sheet([m.root for m in made.values()], os.path.join(os.path.dirname(__file__), '../work/game_buildings.png'))
