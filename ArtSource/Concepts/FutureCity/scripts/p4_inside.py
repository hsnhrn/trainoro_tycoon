import sys; sys.path.insert(0, __import__('os').path.dirname(__file__)); from furniture import *
FINAL = '--final' in sys.argv; start(); sky(47, 232, exposure=-.12); W, D, H = 30., 18., 5.4
ground((400, 400), 'grass', -.12); box((W + 14, D + 12, .2), (0, 0, -.12), 'paving', 0)
box((W, D, .10), (0, 0, -.05), 'sand', 0)                                  # warm walkways
mat('court', (.018, .135, .47), .42, vary=.05); mat('courtL', (.02, .16, .55), .42); mat('courtT', (.005, .24, .27), .42)
# one even floor, so tables can stand anywhere; only a thin line follows the walls
for d, z, m in ((0, .006, 'court'), (.55, .010, 'white'), (.61, .012, 'orange'), (.73, .014, 'court')): plate(rounded(W - 2 * d, D - 2 * d, max(.05, 1.6 - d) if d else .05, 160), z, m, .02)
C = [(x, -4.1) for x in (-10.4, -3.3, 3.9)] + [(x, 3.7) for x in (-10.4, -6.85, -3.3, .3, 3.9)]      # back row: tables added in between
P = [('A', 'o'), ('B', 'b'), ('C', 't'), ('D', 'o'), ('E', 'w'), ('A', 'b'), ('B', 't'), ('C', 'o'), ('D', 'b'), ('E', 'o'), ('C', 'w'), ('A', 't'), ('B', 'o'), ('D', 't'), ('E', 'b'), ('C', 'o')]
for i, (x, y) in enumerate(C):
    table((x, y, .014), 90); a, b = P[2 * i], P[2 * i + 1]
    person(a[0], 'play', (x + .25, y + 2.25, .014), 0, a[1]); person(b[0], 'play', (x - .25, y - 2.25, .014), 180, b[1])
for y, col in ((-7.45, 'orange'), (-.75, 'orange'), (.35, 'blue'), (7.05, 'blue')):
    for k in range(10): separator((-12.45 + k * 2.05, y, .014), 0, col)
# back wall: big soft windows between white ribs, a colour ribbon running along
win = [(-12.0, .9, 4.2, 3.5, 1.2), (-6.9, .9, 4.2, 3.5, 1.2), (4.3, .9, 4.2, 3.5, 1.2), (9.4, .9, 4.2, 3.5, 1.2)]
wall_with(-W / 2 - .24, W / 2 + .24, H, win, 'white', y=D / 2 + .12); 
for i, (x, z, w, h, r) in enumerate(win): arch_window((x, D / 2 + .08, z), w, h, r=r, accent=('orange', 'glowT')[i % 2 and 1], mull=1)
rib_panel((-1.3, D / 2, .0), 6.4, 4.6, mt='wood', phase=.6); text('SPIN CENTRAL', (-1.3, D / 2 - .36, 3.15), .78, 'white', depth=.06); bat((-1.3, D / 2 - .30, .75), 0, .62, 'orange', 18)
T = [i / 60 for i in range(61)]
def ribbon(p, z, mt, h): # low ribbon along a wall
    n = len(p); v = [(*q, z(i / (n - 1))) for i, q in enumerate(p)] + [(*q, z(i / (n - 1)) + h) for i, q in enumerate(p)]; o = obj('ribbon', v, [(i, i + 1, n + i + 1, n + i) for i in range(n - 1)], mt, smooth=False); m = o.modifiers.new('s', 'SOLIDIFY'); m.thickness = .05
ribbon([(-15 + 30 * t, D / 2 - .06) for t in T], lambda t: .14 + .10 * math.sin(t * 9), 'blue', .42); ribbon([(-15 + 30 * t, D / 2 - .10) for t in T], lambda t: .54 + .10 * math.sin(t * 9 + .5), 'orange', .09)
# right wall: round portal, screen, stand
wall_with(-D / 2, D / 2, H, [(-5.6, 0, 2.9, 3.0, 1.35)], 'white', y=W / 2 + .12, axis='Y'); q = portal((W / 2 + .02, -5.6, -.02), 1.62, 'orange', 90 + 180, .7)
rib_panel((W / 2, 2.0, 0), 9.0, 5.0, 90 + 180 + 180, 'white', phase=2.2); screen((W / 2 - .28, 2.0, 2.15), 270 + 180 + 180, 5.0, 2.5)
for k in range(3): open_band([(13.9 - k * .85 + .9 * math.cos(a) * 0, y) for y, a in [(2 + 3.4 * math.sin(math.pi * (i / 30 - .5)), i) for i in range(31)]], 0, 1.05 - k * .35, ('white', 'white', 'white')[k], .84); open_band([(13.9 - k * .85, 2 + 3.2 * (i / 15 - 1)) for i in range(31)], 1.05 - k * .35, 1.13 - k * .35, ('fabricB', 'fabricO', 'fabricB')[k], .5)
for w_, y, k in (('A', .6, 0), ('E', 1.8, 0), ('B', 3.6, 0), ('D', 3.0, 1), ('C', .2, 1)): person(w_, 'sit', (13.75 - k * .85, y, 1.13 - k * .35 - .46), 270)
# lounge corner and reception
counter((12.0, -1.9, .01), -90 + 0, h=1.08); person('D', 'stand', (13.3, -1.9, 0), 270)
sofa((10.8, 7.7, .01), 0, 1.9, 120, 'fabricB'); low_table((10.8, 6.2, .01)); shell_chair((9.5, 5.4, .01), 150, 'fabricO'); person('E', 'sit', (10.2, 7.05, 0), 10)
for x, y in ((14.1, 8.1), (-14.2, 8.2), (14.1, -8.0)): planter((x, y, 0), 0, .62, .62, .5, kind='tall', scale=.42)
for x in (-3.5, 5.5): bench((x, -8.35, 0), 180, 2.4)
for y in (-3.6, 3.2): shrubs(rounded(.5, 2.4, .2, 40, (-14.5, y)), .3, h=.5)
for x in (-14.35,): sofa((x, -.2, .01), 90, 2.2, 60, 'fabricT')
person('C', 'walk', (.3, -.2, .02), 100); person('B', 'stand', (7.6, -.4, .02), 60, 'o'); person('A', 'walk', (11.5, -6.6, 0), 260)
# near walls are cut low, as the game hides them
box((W + .48, .24, .32), (0, -D / 2 - .12, .16), 'white', .08); box((.24, D, .32), (-W / 2 - .12, 0, .16), 'white', .08)
for x in range(-20, 24, 5): tree('round' if x % 2 else 'cloud', (x, D / 2 + 5 + (x % 3), -.1), 1.1)
for y in (-6, 2, 9): tree('round', (W / 2 + 6, y, -.1), 1.0)
slabs(superell(9, 7, 3, 110), 8, 3.5, lambda t, i: 1.1 * math.sin(TAU * 2 * t + i * .6), at=(-16, 42, 0)); slabs(superell(8, 8, 2.4, 110), 10, 3.5, lambda t, i: .9 * math.sin(TAU * 3 * t + i * .5), at=(12, 46, 0), accent='orange')
l = bpy.data.lights.new('soft', 'AREA'); l.energy = 700; l.size = 26; l.color = (1, .95, .88); o = bpy.data.objects.new('soft', l); bpy.context.scene.collection.objects.link(o); o.location = (0, 0, 13); o.visible_camera = False; o.visible_glossy = False
camera((-15.5, -21.5, 14.6), (1.0, .5, .3), 31); render('4_inside', FINAL)
