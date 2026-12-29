"""REGION-001: Crown Bay's exclusive furniture and its table tennis robot.

Run: blender -b -t 2 --python-exit-code 1 -P ArtSource/CrownBay/scripts/build_crown_bay.py [-- --render]
Coordinates are (x, depth from the back, height) in metres, front = +depth, like ClubItems. The robot stands at depth 0,
its parts named after the bone that carries them (positions: Member_B's bind pose), so Unity skins them rigidly.
"""
import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[1]
sys.dont_write_bytecode = True
sys.path.insert(0, str(ROOT.parent / 'ClubItems/scripts'))
from build_club_items import Item, xyz, COLORS, export_furniture, mesh_children, qa_check, run_and_exit
from build_furniture import materials

GOLD, WHITE, TOP, NET, GLASS, METAL, WOOD, DARK, WATER = 'Gold', 'White', 'TableTop', 'Net', 'Glass', 'Metal', 'Wood', 'Rubber', 'Water'
LED, MARBLE, VELVET, BALL, SCREEN = 'Led', 'Marble', 'Velvet', 'Ball', 'Screen'
COLORS.update({LED: (.1, .75, 1, 1), MARBLE: (.88, .86, .83, 1), VELVET: (.03, .05, .16, 1), BALL: (.95, .35, .05, 1),
               GOLD: (.83, .58, .17, 1), TOP: (.03, .1, .3, 1), NET: (.9, .9, .9, 1), WATER: (.10, .45, .55, 1), 'Accent': (.65, .06, .05, 1), 'Bark': (.23, .15, .09, 1), 'Leaves': (.08, .22, .05, 1),
               'Land_Paving': (.6, .57, .5, 1), 'Land_Water': (.03, .16, .22, 1), 'Land_Window': (.02, .03, .05, 1), 'CarPaint': (.5, .02, .03, 1)})


class Crown(Item):
    def blob(self, mat, c, r, n=12, m=7):
        """Ellipsoid: centre and radii (x, depth, height)."""
        x, d, z = c
        rx, rd, rz = r
        rings = []
        for i in range(m):
            t = math.pi * (i + .35) / (m - .3)
            rings.append([xyz((x + rx*math.sin(t)*math.cos(2*math.pi*k/n), d - rd*math.sin(t)*math.sin(2*math.pi*k/n), z - rz*math.cos(t))) for k in range(n)])
        self.loft(mat, rings)

    def table(self, x, d, z, w, dep, thick, line, net, centre=None):
        """A table tennis top (long side along x) with its lines and net."""
        self.block(TOP, x, d, z - thick/2, w, dep, thick, .004)
        up = z + .002
        for s in (-1, 1):
            self.block(WHITE, x, d + s*(dep - line)/2, up, w, line, .004)
            self.block(WHITE, x + s*(w - line)/2, d, up, line, dep - 2*line, .004)
        self.block(WHITE, x, d, up, w - 2*line, centre or line*.3, .0035)
        self.block(NET, x, d, z + net/2 + .003, .012, dep + .06, net)
        self.block(WHITE, x, d, z + net + .001, .018, dep + .066, .014)


def table_bar(b):
    # The bar is a big table tennis table; the guests sit on balls.
    b.table(0, .55, 1.08, 2.74, 1.0, .06, .03, .10)
    b.block(VELVET, 0, .52, .52, 2.3, .55, .98, .02)
    for i in range(9):
        b.block(GOLD, -1.08 + i*.27, .80, .52, .02, .012, .92)
    b.block(LED, 0, .80, 1.0, 2.3, .012, .03)
    for x in (-1.25, 1.25):
        b.block(GOLD, x, .55, .51, .05, .8, 1.02, .008)
    for i, x in enumerate((-.96, -.32, .32, .96)):
        b.profile(GOLD, x, 1.42, [(0, .17), (.02, .17), (.035, .03), (.50, .025)], 12)
        b.blob(BALL if i % 2 else WHITE, (x, 1.42, .66), (.19, .19, .17), 14, 7)
    for i in range(5):  # bottles and glasses on the bar
        b.profile(GLASS if i % 2 else GOLD, -1.0 + i*.12, .25, [(1.078, .03), (1.24, .032), (1.29, .012), (1.35, .012)], 8)


def ball_chair(b):
    # A big ball, open at the front, on a gold foot.
    b.profile(GOLD, 0, .52, [(0, .33), (.03, .33), (.05, .06), (.24, .05)], 16)
    n, r, inner, cz = 18, .52, .45, .74
    rings = []
    for rad, steps in ((r, range(9)), (inner, range(8, -1, -1))):
        for i in steps:
            t = .06 + (2.02 - .06) * i / 8
            # rings round an axis that looks forward and a little up
            ring = []
            for k in range(n):
                a = 2*math.pi*k/n
                u, v, w = rad*math.sin(t)*math.cos(a), rad*math.sin(t)*math.sin(a), -rad*math.cos(t)
                c, s = math.cos(.30), math.sin(.30)
                ring.append(xyz((u, .52 + w*c - v*s, cz + v*c + w*s)))
            rings.append(ring)
    b.loft(WHITE, rings)
    b.blob(BALL, (0, .54, .42), (.33, .33, .10), 14, 6)
    b.blob(BALL, (0, .20, .66), (.28, .14, .24), 14, 6)


def bat_coffee_table(b):
    b.table(0, .38, .42, 1.37, .76, .03, .015, .076)
    for x in (-.5, .5):
        for d in (.12, .64):
            b.bar(GOLD, (x, d, 0), (x*.92, d + (.05 if d < .3 else -.05), .39), .018, 8)
    b.profile(BALL, .35, .3, [(.424, .07), (.434, .07)], 16)   # a bat on the table
    b.block(WOOD, .35, .41, .43, .025, .09, .014)
    b.blob(WHITE, (-.3, .5, .437), (.02, .02, .02), 8, 5)


def hot_tub(b):
    r, c = 1.05, 1.05
    seg = 28
    def ring(rad, z):
        return [xyz((rad*math.cos(2*math.pi*k/seg), c - rad*math.sin(2*math.pi*k/seg), z)) for k in range(seg)]
    b.loft(MARBLE, [ring(r - .04, 0), ring(r - .02, .72), ring(r, .74), ring(r, .80), ring(.80, .80), ring(.78, .45), ring(.55, .44), ring(.53, .15)])
    b.loft(WATER, [ring(.779, .60), ring(.779, .68)])
    b.loft(GOLD, [ring(r + .017, .107), ring(r + .017, .157)])
    for i in range(8):
        a = 2*math.pi*i/8
        b.blob(WHITE, (.45*math.cos(a), c + .45*math.sin(a), .685), (.09, .07, .016), 8, 5)
    b.bar(GOLD, (.62, 1.95, .1), (.62, 1.95, 1.15), .018)
    b.bar(GOLD, (.62, 1.95, 1.15), (.62, 1.55, 1.15), .018)
    b.bar(GOLD, (.62, 1.55, 1.15), (.62, 1.55, .8), .018)
    b.blob(BALL, (-.3, .8, .75), (.09, .09, .09), 10, 6)


def sauna(b):
    w, dep, h = 2.0, 1.6, 2.15
    b.block(WOOD, 0, dep/2, .05, w, dep, .10)
    b.block(WOOD, 0, dep/2, h - .05, w, dep, .10)
    b.block(WOOD, 0, .045, h/2, w - .06, .07, h - .16)
    for s in (-1, 1):
        b.block(WOOD, s*(w/2 - .045), dep/2, h/2, .07, dep - .03, h - .16)
        for i in range(5):
            b.block(GOLD, s*(w/2 - .008), .2 + i*.3, h/2, .012, .02, h - .3)
    for z, d in ((.45, .85), (.85, .42)):
        for i in range(4):
            b.block(WOOD, 0, d - .18 + i*.115, z, w - .14, .095, .04)
        b.block(WOOD, 0, d - .19, z/2 + .03, w - .15, .03, z - .09)
    b.block(GLASS, -.325, dep - .03, h/2, 1.23, .015, h - .16)
    b.block(GLASS, .625, dep - .03, h/2, .62, .015, h - .16)
    b.block(GOLD, .30, dep - .03, h/2, .035, .04, h - .15)
    b.block(GOLD, .40, dep - .012, 1.05, .025, .03, .35)
    b.block(DARK, .72, .55, .45, .34, .34, .62, .01)
    for i in range(6):
        b.blob(METAL, (.64 + .08*(i % 3), .48 + .13*(i//3), .79), (.06, .06, .045), 7, 5)
    b.block(LED, 0, .09, h - .13, w - .25, .02, .025)


def studio_desk(b):
    # Presenters' desk in front of its own back wall.
    b.block(VELVET, 0, .05, 1.2, 3.0, .08, 2.4, .01)
    b.block(SCREEN, 0, .10, 1.55, 1.9, .03, 1.07, .01)
    for x in (-1.25, 1.25):
        b.block(LED, x, .10, 1.25, .05, .02, 2.1)
    b.block(LED, 0, .10, 2.30, 2.45, .02, .04)
    n = 9
    for i in range(n):  # a curved front
        a = math.radians(-52 + 104*i/(n - 1))
        x, d = 1.15*math.sin(a), 1.15 + .75*math.cos(a)
        b.block(WHITE, x, d - .1, .42, .27, .07, .84, .008)
        b.block(LED, x, d - .1, .20, .275, .09, .03)
    b.block(TOP, 0, 1.70, .87, 1.8, .55, .05, .015)
    b.block(GOLD, 0, 1.70, .84, 1.84, .58, .015)
    for x in (-.45, .45):
        b.profile(METAL, x, 1.0, [(0, .22), (.03, .22), (.05, .03), (.46, .03)], 12)
        b.blob(VELVET, (x, 1.0, .52), (.25, .24, .07), 12, 6)
        b.blob(VELVET, (x, .80, .78), (.23, .07, .32), 12, 6)
        b.profile(DARK, x*.8, 1.62, [(.895, .035), (.905, .035), (.91, .006), (1.05, .006), (1.06, .016), (1.10, .016)], 8)


def studio_camera(b):
    for a in (90, 210, 330):
        t = math.radians(a)
        b.bar(DARK, (.36*math.cos(t), .45 + .36*math.sin(t), .05), (0, .45, .42), .025)
        b.blob(DARK, (.36*math.cos(t), .45 + .36*math.sin(t), .05), (.05, .05, .05), 8, 5)
    b.bar(METAL, (0, .45, .35), (0, .45, 1.26), .045, 12)
    b.block(DARK, 0, .42, 1.38, .24, .52, .28, .02)
    b.block(METAL, 0, .42, 1.535, .06, .3, .05, .008)
    b.bar(DARK, (0, .68, 1.38), (0, .85, 1.38), .085, 14)
    b.bar(GLASS, (0, .85, 1.38), (0, .862, 1.38), .075, 14)
    b.block(SCREEN, -.2, .2, 1.45, .16, .03, .12)
    b.blob(BALL, (.09, .64, 1.525), (.02, .02, .02), 8, 5)
    b.bar(METAL, (.13, .25, 1.3), (.3, .04, 1.15), .012)


def led_wall(b):
    # The picture is a quad Unity lays on the front (0.22 m deep, 3.8 x 2.0 m, centre 1.35 m up).
    b.block(DARK, 0, .16, 1.35, 4.0, .10, 2.2, .012)
    b.block(GOLD, 0, .16, 2.47, 4.0, .11, .04)
    b.block(GOLD, 0, .16, .23, 4.0, .11, .04)
    for x in (-1.6, 1.6):
        b.block(DARK, x, .22, .03, .12, .44, .06)
        b.block(DARK, x, .08, .75, .08, .05, 1.4)


def robot_dock(b):
    b.block(DARK, 0, .45, .04, 1.0, .9, .08, .02)
    b.block(WHITE, 0, .08, 1.05, .9, .14, 2.02, .05)
    b.block(LED, 0, .155, 1.05, .10, .012, 1.7)
    seg = 24
    for r0, z0, z1 in ((.36, .081, .09),):
        b.loft(LED, [[xyz((r*math.cos(2*math.pi*k/seg), .5 - r*math.sin(2*math.pi*k/seg), z)) for k in range(seg)] for r, z in ((r0, z0), (r0, z1), (r0 - .04, z1 + .001))])
    b.profile(DARK, 0, .5, [(.09, .30), (.10, .30)], 24)
    for s in (-1, 1):
        b.block(GOLD, s*.44, .28, 1.05, .03, .38, 1.96, .01)
        b.bar(METAL, (s*.36, .15, 1.25), (s*.24, .32, 1.25), .02)
    b.block(SCREEN, .28, .16, 1.55, .18, .02, .26)


def bat_sculpture(b):
    b.block(MARBLE, 0, .6, .12, 1.5, 1.2, .24, .02)
    b.block(GOLD, 0, .6, .25, 1.3, 1.0, .02)
    # Giant bat, standing on its handle, leaning back a little.
    seg = 28
    def disc(rx, rz, d, zc):
        return [xyz((rx*math.cos(2*math.pi*k/seg), d + .06*(rz*math.sin(2*math.pi*k/seg)), zc + rz*math.sin(2*math.pi*k/seg))) for k in range(seg)][::-1]
    zc = 1.72
    b.loft(WOOD, [disc(.68, .74, .48, zc), disc(.70, .76, .50, zc), disc(.70, .76, .56, zc), disc(.68, .74, .58, zc)])
    b.loft('Accent', [disc(.675, .735, .581, zc), disc(.675, .735, .615, zc)])
    b.loft(DARK, [disc(.675, .735, .445, zc), disc(.675, .735, .479, zc)])
    b.block(WOOD, 0, .52, .64, .24, .16, .78, .04)
    b.block(GOLD, 0, .52, .31, .28, .20, .09, .01)
    b.blob(WHITE, (.40, .88, .53), (.29, .29, .29), 20, 11)


def academy_station(b):
    # Ball-tracking analysis: three screens over a console, two stools.
    b.block(DARK, 0, .05, 1.5, 2.1, .06, 1.0, .01)
    for i in range(3):
        b.block(SCREEN, -.68 + i*.68, .09, 1.55, .62, .03, .72, .006)
    b.block(LED, 0, .09, 1.06, 2.0, .02, .03)
    for x in (-1.0, 1.0):
        b.block(METAL, x, .06, .5, .06, .06, 1.0)
    b.block(WHITE, 0, .42, .78, 2.0, .55, .05, .015)
    for x in (-.9, .9):
        b.block(GOLD, x, .42, .38, .05, .45, .76)
    b.block(TOP, 0, .45, .81, .55, .3, .01)
    b.block(NET, 0, .45, .83, .006, .32, .045)
    for x in (-.65, .65):
        b.block(DARK, x, .45, .815, .42, .16, .018, .004)
        b.profile(METAL, x, .92, [(0, .17), (.02, .17), (.04, .025), (.46, .025)], 12)
        b.blob(BALL, (x, .92, .52), (.18, .18, .08), 12, 6)


def robot(b):
    """Slim white robot; joints dark, chest and visor glowing. Right = +x (Unity's character space)."""
    def P(name):
        return b.part(name, (0, 0, 0))
    p = P('pelvis'); p.blob(WHITE, (0, 0, 1.0), (.155, .11, .095), 14, 7); p.blob(DARK, (0, 0, 1.09), (.10, .08, .07), 12, 6)
    s = P('spine_01'); s.blob(DARK, (0, -.015, 1.17), (.10, .08, .08), 12, 6)
    c = P('spine_03')
    c.blob(WHITE, (0, -.01, 1.37), (.20, .135, .17), 16, 9)
    c.blob(LED, (0, .112, 1.40), (.05, .022, .05), 12, 6)
    c.block(GOLD, 0, .105, 1.29, .16, .03, .016, .004)
    c.blob(DARK, (0, 0, 1.53), (.06, .06, .06), 10, 6)
    n = P('neck_01'); n.bar(DARK, (0, .01, 1.53), (0, .03, 1.66), .042, 10)
    h = P('head')
    h.blob(WHITE, (0, .045, 1.775), (.102, .118, .125), 16, 10)
    h.blob(DARK, (0, .10, 1.785), (.083, .072, .062), 14, 8)
    for x in (-.034, .034):
        h.blob(LED, (x, .168, 1.79), (.017, .010, .020), 8, 6)
    for x in (-.104, .104):
        h.blob(GOLD, (x, .045, 1.775), (.018, .04, .04), 10, 6)
    for side, sx in (('l', -1), ('r', 1)):
        sh, el, wr = (sx*.198, .021, 1.484), (sx*.374, .021, 1.283), (sx*.511, .215, 1.152)
        def mid(a, e, t): return tuple(a[i] + (e[i] - a[i])*t for i in range(3))
        u = P(f'upperarm_{side}')
        u.blob(GOLD, sh, (.062, .062, .062), 12, 7)
        u.bar(WHITE, mid(sh, el, .16), mid(sh, el, .86), .046, 12)
        f = P(f'lowerarm_{side}')
        f.blob(DARK, el, (.045, .045, .045), 10, 6)
        f.bar(WHITE, mid(el, wr, .14), mid(el, wr, .90), .040, 12)
        f.bar(LED, mid(el, wr, .70), mid(el, wr, .74), .0415, 12)
        w = P(f'hand_{side}')
        w.blob(DARK, wr, (.032, .032, .032), 10, 6)
        tip = tuple(wr[i] + (wr[i] - el[i])*.33 for i in range(3))
        w.blob(DARK, mid(wr, tip, .75), (.036, .045, .040), 10, 6)
        hip, knee, ankle = (sx*.114, -.004, 1.0), (sx*.156, .031, .546), (sx*.202, .015, .093)
        t = P(f'thigh_{side}')
        t.blob(GOLD, (sx*.120, 0, .95), (.075, .078, .075), 12, 7)
        t.bar(WHITE, mid(hip, knee, .16), mid(hip, knee, .90), .062, 12)
        k = P(f'calf_{side}')
        k.blob(DARK, knee, (.058, .060, .060), 12, 7)
        k.bar(WHITE, mid(knee, ankle, .12), mid(knee, ankle, .88), .050, 12)
        k.bar(LED, mid(knee, ankle, .62), mid(knee, ankle, .65), .0515, 12)
        o = P(f'foot_{side}')
        o.blob(DARK, ankle, (.042, .042, .042), 10, 6)
        o.block(WHITE, sx*.205, .075, .045, .10, .26, .085, .022)
        o.block(DARK, sx*.205, .075, .008, .104, .265, .016, .003)


# ---- the waterfront (landscape props; material names = EnvMaterialKeys in SurroundingsBuilder)

def palm(b):
    pts = [(0, 0, 0), (.10, 0, 1.6), (.28, 0, 3.3), (.55, 0, 5.0), (.90, 0, 6.6)]
    rings = []
    for i, (x, d, z) in enumerate(pts):
        r = .23 - .028*i
        rings.append([xyz((x + r*math.cos(2*math.pi*k/8), d - r*math.sin(2*math.pi*k/8), z)) for k in range(8)])
    b.loft('Bark', rings)
    for i in range(11):
        a = 2*math.pi*i/11 + (i % 2)*.12
        lift, reach = (.75, 2.3) if i % 2 else (.15, 2.9)
        ca, sa = math.cos(a), math.sin(a)
        rings = []
        for t, w in ((0, .07), (.25, .34), (.55, .40), (.8, .26), (1, .03)):
            r = reach*t
            z = 6.55 + .007*i + lift*math.sin(math.pi*min(1, t*1.1)) - 1.5*t*t
            c = (.90 + r*ca, r*sa)
            side = (-sa*w, ca*w)
            ring = [(c[0] - side[0], c[1] - side[1], z - .22*w), (c[0], c[1], z - .03), (c[0] + side[0], c[1] + side[1], z - .22*w), (c[0], c[1], z + .05)]
            rings.append([xyz(p) for p in ring])
        b.loft('Leaves', rings)
    b.blob('Leaves', (.90, 0, 6.5), (.26, .26, .24), 8, 5)


def fountain(b):
    n = 32
    def ring(r, z):
        return [xyz((r*math.cos(2*math.pi*k/n), -r*math.sin(2*math.pi*k/n), z)) for k in range(n)]
    b.loft('Land_Paving', [ring(4.3, 0), ring(4.3, .55), ring(3.8, .55), ring(3.8, .15)])
    b.loft('Land_Water', [ring(3.81, .34), ring(3.81, .40)])
    b.profile('Land_Paving', 0, 0, [(.1, .5), (.9, .35), (1.05, 1.5), (1.25, 1.65)], 24)
    b.profile('Land_Water', 0, 0, [(1.2, 1.5), (1.29, 1.5)], 24)
    # the giant ball the water runs over
    b.blob('White', (0, 0, 2.15), (.95, .95, .95), 24, 13)
    for i in range(10):
        a = 2*math.pi*i/10
        ca, sa = math.cos(a), math.sin(a)
        path = [(3.2, .38), (2.7, 1.15), (2.2, 1.45), (1.75, 1.35)]
        for (r0, z0), (r1, z1) in zip(path, path[1:]):
            b.bar('Glass', (r0*ca, r0*sa, z0), (r1*ca, r1*sa, z1), .035, 6)


def flagpole(b):
    b.profile('Land_Paving', 0, 0, [(0, .3), (.25, .3)], 12)
    b.profile('Metal', 0, 0, [(.2, .06), (8.0, .035)], 8)
    b.blob('Metal', (0, 0, 8.05), (.08, .08, .08), 8, 5)
    rings = []
    for i in range(8):
        x = .04 + i*.30
        d = .12*math.sin(i*1.1)*i/7
        rings.append([xyz((x, d - .012, 6.4)), xyz((x, d + .012, 6.4)), xyz((x, d + .012, 7.8)), xyz((x, d - .012, 7.8))])
    b.loft('CarPaint', rings)


def yacht(b):
    def hull(x, w, z0, z1):
        return [xyz((x, -w*.55, z0)), xyz((x, w*.55, z0)), xyz((x, w, z1)), xyz((x, -w, z1))]
    b.loft('White', [hull(-8, 1.9, -.3, 1.5), hull(-3, 2.2, -.35, 1.55), hull(3, 1.9, -.3, 1.75), hull(6.5, 1.0, .1, 2.0), hull(8.2, .08, 1.2, 2.2)])
    b.block('Wood', -5.6, 0, 1.56, 4.4, 3.4, .06)
    b.block('White', -.6, 0, 2.35, 6.4, 3.0, 1.6, .15)
    b.block('Land_Window', -.5, 0, 2.55, 6.5, 3.06, .6, .02)
    b.block('White', -1.3, 0, 3.7, 4.0, 2.4, 1.1, .12)
    b.block('Land_Window', -1.2, 0, 3.8, 4.1, 2.46, .5, .02)
    b.block('White', -1.6, 0, 4.35, 3.6, 2.6, .12, .03)
    b.bar('Metal', (-1.6, 0, 4.4), (-2.2, 0, 6.2), .05, 6)
    for s in (-1, 1):
        b.bar('Metal', (2.8, s*1.8, 2.25), (6.4, s*.9, 2.55), .02, 5)
        for x, d, z in ((2.9, 1.76, 1.7), (4.6, 1.35, 1.85), (6.3, .9, 1.95)):
            b.bar('Metal', (x, s*d, z), (x, s*d, z + .62), .018, 5)


MODELS = {'Palm': palm, 'Fountain_Ball': fountain, 'Flagpole': flagpole, 'Yacht': yacht, 'TableBar': table_bar, 'BallChair': ball_chair, 'TableCoffee': bat_coffee_table, 'HotTub': hot_tub, 'Sauna': sauna,
          'StudioDesk': studio_desk, 'StudioCamera': studio_camera, 'LedWall': led_wall, 'RobotDock': robot_dock,
          'BatSculpture': bat_sculpture, 'AcademyStation': academy_station, 'Robot': robot}


def main():
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    materials()
    for name, colour in COLORS.items():
        m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
        m.diffuse_color = colour
        m.use_nodes = True
        s = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
        if name in (GOLD, LED, MARBLE, VELVET, BALL, TOP, NET, WATER, 'Accent'):
            s.inputs['Base Color'].default_value = colour
            s.inputs['Metallic'].default_value = 1 if name == GOLD else 0
            s.inputs['Roughness'].default_value = .3 if name in (GOLD, MARBLE, BALL) else .6
            if name == LED:
                s.inputs['Emission Color'].default_value = colour
                s.inputs['Emission Strength'].default_value = 3
    report, bad = {}, []
    for i, (name, make) in enumerate(MODELS.items()):
        b = Crown(name)
        make(b)
        root = b.finish()
        parts = mesh_children(root)
        for o in parts:
            o.data.shade_smooth()
            o.data.set_sharp_from_angle(angle=math.radians(42))
        qa = qa_check.run(objects=[o.name for o in parts], profile='game')
        bpy.context.view_layer.update()
        pts = [o.matrix_world @ v.co for o in parts for v in o.data.vertices]
        dims = [round(max(p[k] for p in pts) - min(p[k] for p in pts), 3) for k in range(3)]
        tris = sum(len(p.vertices) - 2 for o in parts for p in o.data.polygons)
        report[name] = dict(size=dims, low=[round(min(p[k] for p in pts), 3) for k in range(3)], triangles=tris, parts=len(parts), errors=qa['errors'])
        print('CHECK', name, report[name], flush=True)
        if qa['errors']:
            bad.append(name)
        assert export_furniture(root, ROOT / 'export' / f'{name}.fbx')['ok']
        root.location = ((i % 4 - 1.5)*4.4, -(i // 4)*4.2, 0)
    (ROOT / 'review/qa.json').write_text(json.dumps(report, indent=1))
    print('BAD', bad)
    if '--render' in sys.argv:
        sc = bpy.context.scene
        sc.render.engine = 'BLENDER_WORKBENCH'
        sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'MATERIAL'; sc.display.shading.show_cavity = True
        sc.render.resolution_x, sc.render.resolution_y = 1500, 1000
        cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); sc.collection.objects.link(cam); sc.camera = cam
        cam.data.type = 'ORTHO'; cam.data.ortho_scale = 18
        look = Vector((0, -4.8, .6)); cam.location = look + Vector((6, -16, 11)); cam.rotation_euler = (look - cam.location).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = str(ROOT / 'review/overview.png'); bpy.ops.render.render(write_still=True)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(ROOT / 'CrownBay.blend'))


if __name__ == '__main__':
    run_and_exit(main)
