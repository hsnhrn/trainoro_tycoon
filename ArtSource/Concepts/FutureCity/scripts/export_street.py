"""CITY-001 step 1: light game models of the cars and street objects, under the old file names.
blender -b --factory-startup -P export_street.py -- [--write] [names...]   (without --write: only a picture)"""
import sys, os; sys.path.insert(0, os.path.dirname(__file__))
from gamekit import *
import gamekit
def curve(pts, t):
    n = len(pts); i = max(0, min(n - 2, next((k - 1 for k in range(1, n) if t <= pts[k][0]), n - 2))); (x0, y0), (x1, y1) = pts[i], pts[i + 1]
    def sl(k): a, b = pts[max(0, k - 1)], pts[min(n - 1, k + 1)]; return (b[1] - a[1]) / (b[0] - a[0])
    h = x1 - x0; u = max(0, min(1, (t - x0) / h)); return (2 * u ** 3 - 3 * u * u + 1) * y0 + (u ** 3 - 2 * u * u + u) * h * sl(i) + (3 * u * u - 2 * u ** 3) * y1 + (u ** 3 - u * u) * h * sl(i + 1)
R_POD = [(0, .0), (.12, .36), (.32, .62), (.55, .66), (.8, .56), (1, .12)]; R_SAL = [(0, .0), (.16, .24), (.36, .50), (.52, .565), (.7, .50), (.88, .24), (1, .02)]
R_SUV = [(0, .0), (.14, .32), (.28, .60), (.5, .67), (.75, .63), (.92, .44), (1, .12)]; R_SPO = [(0, .0), (.2, .22), (.42, .42), (.55, .45), (.75, .34), (1, .02)]
S_POD = [(0, .62), (.15, .80), (.5, .88), (.85, .90), (1, .78)]; S_SAL = [(0, .52), (.08, .76), (.18, .87), (.38, .85), (.7, .90), (.92, .92), (1, .74)]
S_SUV = [(0, .72), (.08, .94), (.35, 1.02), (.7, 1.08), (.93, 1.10), (1, .92)]; S_SPO = [(0, .42), (.08, .68), (.18, .83), (.36, .75), (.55, .74), (.80, .90), (.94, .86), (1, .66)]
CARS = {
 'Car_Hatchback':    dict(L=4.00, W=1.80, wb=2.60, r=.34, zb=.20, sh=S_POD, cab=(.05, .965), roof=R_POD, q=3.0, roofy=(.36, .80), acc='orange', two=True),
 'Car_Saloon':       dict(L=4.56, W=1.82, wb=2.80, r=.36, zb=.19, sh=S_SAL, cab=(.20, .93), roof=R_SAL, q=3.0, roofy=(.42, .72), acc='orange'),
 'Car_Estate':       dict(L=4.66, W=1.84, wb=2.85, r=.39, zb=.26, sh=[(a, b * .93) for a, b in S_SUV], cab=(.17, .975), roof=[(a, b * .95) for a, b in R_SUV], q=3.6, roofy=(.33, .86), acc='white', two=True),
 'Car_LuxurySaloon': dict(L=5.20, W=1.98, wb=3.25, r=.39, zb=.18, sh=S_SAL, cab=(.22, .95), roof=[(a, b * 1.02) for a, b in R_SAL], q=3.0, roofy=(.42, .76), acc='gold'),
 'Car_LuxuryCoupe':  dict(L=4.80, W=1.98, wb=2.85, r=.38, zb=.15, sh=[(a, b * .98) for a, b in S_SPO], cab=(.25, .92), roof=[(a, b * 1.1) for a, b in R_SPO], q=2.6, roofy=(.46, .74), acc='orange'),
 'Car_LuxurySUV':    dict(L=5.05, W=2.04, wb=3.10, r=.43, zb=.29, sh=S_SUV, cab=(.17, .975), roof=R_SUV, q=3.6, roofy=(.30, .86), acc='gold'),
 'Car_Roadster':     dict(L=4.45, W=1.96, wb=2.65, r=.37, zb=.13, sh=[(a, b * .95) for a, b in S_SPO], cab=(.30, .84), roof=[(a, b * .95) for a, b in R_SPO], q=2.6, roofy=(.52, .60), acc='teal'),
}
def car(name):
    """Nose along -Y. Body = CarPaint, everything else in the palette."""
    s = CARS[name]; m = Model(name); L, W, r, zb = s['L'], s['W'], s['r'], s['zb']; R = r * 1.10; ax = [-s['wb'] / 2 - .01 * L, s['wb'] / 2 - .01 * L]
    ys = {-.5 * L * k for k in (.9995, .994, .975, .94, .88)} | {.5 * L * k for k in (.9995, .992, .97, .93)}
    for a in ax: ys |= {a + R * k for k in (-1.0, -.985, -.86, -.56, 0, .56, .86, .985, 1.0)}
    mid = (ax[0] + ax[1]) / 2; ys |= {ax[0] + R + (ax[1] - ax[0] - 2 * R) * k for k in (.25, .5, .75)}; ys = sorted(ys)
    xs = [(0, 0), (.80, 0), (.955, .06), (.985, .30), (1.0, .56), (.975, .80), (.88, .93), (.55, 1.0), (0, 1.03)]; rings = []
    def half(y):
        t = y / L + .5; u = 2 * t - 1; e = max(0, 1 - abs(u) ** 6) ** (1 / 6); hv = max(0, 1 - abs(u) ** (s['q'] * 2.2)) ** (1 / 2.2); top = curve(s['sh'], t); c = zb + (top - zb) * .55; low = zb
        for i, a in enumerate(ax):
            d = abs(y - a)
            if d < R * .99: low = max(low, r + math.sqrt(R * R - d * d))
        P = []
        for k, (x, z) in enumerate(xs):
            zz = c + (zb + (top - zb) * z - c) * (.10 + .90 * hv); zz = max(zz, low + .004 * k) if low > zb else zz; P.append((W / 2 * x * (.25 + .75 * e if e < .999 else 1) if x else 0, zz))
        return P
    H = [half(y) for y in ys]; rings = [[Vector((x, y, z)) for x, z in h] + [Vector((-x, y, z)) for x, z in h[-2:0:-1]] for y, h in zip(ys, H)]; n = len(rings[0]); nb = len(rings)
    under = lambda j: j in (0, 1, n - 1, n - 2)
    v = [p for q in rings for p in q]; paint, low = [], []
    for i in range(nb - 1):
        for j in range(n): (low if under(j) else paint).append((i * n + j, (i + 1) * n + j, (i + 1) * n + (j + 1) % n, i * n + (j + 1) % n))
    paint += [tuple(range(n)), tuple((nb - 1) * n + j for j in range(n))[::-1]]
    f0 = v[paint[len(paint) // 2][0]]; m.add(v, paint, '-', 'CarPaint', False); m.add(v, low, 'charcoal', 'City', False)
    # cabin: a dark glass bubble with a painted roof
    a, b = s['cab']; ry = s['roofy']; Q = sorted([0, .03, .10, .20, .9, .97, 1] + [ry[0], ry[1], (ry[0] + ry[1]) / 2] + ([.32] if ry[0] > .4 else []) + ([.80] if ry[1] < .75 else [])); K = 12; cr = []
    for q in Q:
        t = a + (b - a) * q; u = 2 * q - 1; h = max(.004, curve(s['roof'], q)); z0 = curve(s['sh'], t) - .13; e = max(0, 1 - abs(u) ** 3.4) ** (1 / 3.4); w = W / 2 * .895 * (.12 + .88 * e); row = []
        for j in range(K + 1):
            c = math.pi * j / K; x, z = math.cos(c), max(0, math.sin(c)); zz = z ** .62; row.append(Vector((w * math.copysign(abs(x) ** .55, x) * (1 - .27 * zz ** 1.5), (t - .5) * L, z0 + (h + .13) * zz)))
        cr.append(row)
    cv = [p for q in cr for p in q]; g, rf = [], []
    for i in range(len(Q) - 1):
        for j in range(K): (rf if ry[0] - .001 <= Q[i] and Q[i + 1] <= ry[1] + .001 and 3 <= j < K - 3 else g).append((i * (K + 1) + j, (i + 1) * (K + 1) + j, (i + 1) * (K + 1) + j + 1, i * (K + 1) + j + 1))
    m.add(cv, g, 'glass', 'City', False); m.add(cv, rf, '-', 'CarPaint', False)
    # lights: one line right across nose and tail (a flat ribbon on the body), an accent along the sill
    def ribbon(rows, z0, z1, cell, side=None):
        P = []
        def at(i, zf, sx):
            h = H[i]; k = 4 if zf < .80 else 5; (x0, a0), (x1, a1) = h[k], h[k + 1]; f = (zf - xs[k][1]) / (xs[k + 1][1] - xs[k][1]); return Vector((sx * (x0 + (x1 - x0) * f), ys[i], a0 + (a1 - a0) * f))
        seq = [(i, 1) for i in rows] + [(i, -1) for i in rows[::-1]] if side is None else [(i, side) for i in rows]; c = Vector((0, 0, .5)); vv = []
        for i, sx in seq:
            for zf in (z0, z1): p = at(i, zf, sx); d = Vector((sx * (1 if i not in (0, nb - 1) else .3), (ys[i] / L * 2) ** 7 * 1.5, .15)); vv.append(p + d.normalized() * .010)
        ff = [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(len(seq) - 1)]; d = [vv[f[0]] + vv[f[3]] for f in ff]
        for f, o in zip(ff, d): m.add([vv[k] for k in f], [(0, 1, 2, 3)], cell, 'City', Vector((o.x, o.y * 1.0, 0)))
    front = [i for i, y in enumerate(ys) if y <= -.5 * L * .88 + 1e-6][::-1]; back = [i for i, y in enumerate(ys) if y >= .5 * L * .93 - 1e-6]
    ribbon(front, .60, .71, 'glow'); ribbon(back, .66, .76, 'red')
    door = [i for i, y in enumerate(ys) if ax[0] + R * .99 < y < ax[1] - R * .99]
    for sx in (-1, 1):
        vv = [Vector((sx * (W / 2 * .962 + .012), ys[i], zb + dz)) for i in door for dz in (.050, .085)]; m.add(vv, [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(len(door) - 1)], s['acc'], 'City', (sx, 0, 0))
        y = (door and ys[door[len(door) // 2]] or 0) + .02 * L # a thin door gap
        h = half(y); vv = [Vector((sx * (x + .004), y + dy, z)) for x, z in h[2:7] for dy in (-.008, .008)]; m.add(vv, [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(4)], 'dark', 'City', (sx, 0, .1))
        for yw in ax: # wheels
            x = W / 2 * .985; seg = 16; ring = lambda q, xx: [Vector((sx * xx, yw + math.cos(TAU * i / seg) * q, r + math.sin(TAU * i / seg) * q)) for i in range(seg)]
            rr = [ring(r, x - .22), ring(r, x - .03), ring(r * .93, x), ring(r * .74, x), ring(r * .72, x - .025)]; vv = [p for q in rr for p in q]
            m.add(vv, [(i * seg + j, i * seg + (j + 1) % seg, (i + 1) * seg + (j + 1) % seg, (i + 1) * seg + j) for i in range(4) for j in range(seg)], ['rubber'] * (3 * seg) + ['metal'] * seg, 'City', False if sx < 0 else False)
            if sx < 0: # mirrored winding
                P = m.parts['City']; k = 4 * seg; P[1][-k:] = [f[::-1] for f in P[1][-k:]]
            m.disc(r * .72, (sx * (x - .025), yw, r), (sx, 0, 0), 'dark', seg)
            for k in range(5):
                an = TAU * k / 5 + .3; d = Vector((0, math.cos(an), math.sin(an))); w = Vector((0, -d.z, d.y)); c = Vector((sx * (x - .008), yw, r)); tw = w * .03 + d * .10
                m.add([c + d * r * .10 - w * r * .10, c + d * r * .10 + w * r * .10, c + d * r * .72 + tw + w * r * .10, c + d * r * .72 + tw - w * r * .10], [(0, 1, 2, 3)], 'metal', 'City', (sx, 0, 0))
            m.disc(r * .17, (sx * (x - .001), yw, r), (sx, 0, 0), s['acc'], 8)
            m.disc(r * .98, (sx * (W / 2 - .24), yw, r), (sx, 0, 0), 'dark', 16)
        ym = (a + (b - a) * .17 - .5) * L; z = curve(s['sh'], ym / L + .5) + .01; X = W / 2 # camera mirrors
        m.loft([[Vector((sx * (X + dx), ym + dy * k, z + dz * k)) for dy, dz in ((-.05, 0), (0, -.045), (.06, 0), (0, .045))] for dx, k in ((-.20, .45), (.0, .9), (.07, .8))], '-', 'CarPaint', (False, True))
    return m
# ------------------------------------------------------------------ street objects
def lamp():
    m = Model('LampPost'); s = spline([(0, 0, .05), (0, 0, 3.0), (0, .03, 4.6), (0, -.12, 5.5), (0, -.42, 5.88)], 3); m.tube(s, lambda t: .085 - .035 * t, 'white', seg=8); m.cyl(.155, .10, (0, 0, .05), 'charcoal', seg=12, r2=.12); m.cyl(.10, .16, (0, 0, 1.0), 'orange', seg=10, caps=(True, True))
    c = Vector((0, -.83, 5.90)); R = .41; n = 18; P = lambda i, q, z: c + Vector((math.cos(TAU * i / n) * q, math.sin(TAU * i / n) * q, z)); pr = [(R + .06, -.03), (R + .045, .05), (R - .045, .05), (R - .06, -.03)]
    v = [P(i, q, z) for i in range(n) for q, z in pr]; f = [(i * 4 + j, i * 4 + j + 1, (i + 1) % n * 4 + j + 1, (i + 1) % n * 4 + j) for i in range(n) for j in range(3)]; m.add(v, f, 'white', out=None)
    m.add([P(i, q, -.03) for i in range(n) for q in (R + .06, R - .06)], [(2 * i, 2 * i + 1, (2 * i + 3) % (2 * n), (2 * i + 2) % (2 * n)) for i in range(n)], 'glow', out=(0, 0, -1)); return m
def bench():
    m = Model('Bench_Outdoor'); L = 1.72; P = spline([Vector(q) for q in ((-.24, .44), (.0, .42), (.17, .45), (.26, .58), (.31, .76), (.34, .92))], 2); n = len(P); rows = []
    for x in (-L / 2, L / 2):
        up, dn = [], []
        for i, p in enumerate(P): d = (P[min(n - 1, i + 1)] - P[max(0, i - 1)]).normalized(); q = Vector((-d.y, d.x)) * .022; up.append(Vector((x, *(p + q)))); dn.append(Vector((x, *(p - q))))
        rows.append(up + dn[::-1])
    m.loft(rows, 'wood')
    for sx in (-1, 1): m.frame(rrect(-.24, .0, .36, .70, .20, 5), (-.035, .035), .055, 'white', to=lambda x, y, z, sx=sx: Vector((sx * (L / 2 + .005) + y, x, z)))
    m.box((L - .1, .05, .03), (0, .03, .385), 'orange'); return m
def bikes():
    m = Model('BikeRack'); m.box((2.4, .16, .05), (0, 0, .025), 'charcoal', bottom=False)
    for i, c in enumerate(('orange', 'white', 'blue', 'white')): x = (i - 1.5) * .68; m.tube([(x, math.sin(TAU * k / 14) * .30, .43 + math.cos(TAU * k / 14) * .385) for k in range(14)], .033, c, seg=5, closed=True)
    return m
def hedge():
    m = Model('Hedge_2m'); pr = [(-.36, .30), (-.42, .55), (-.40, .85), (-.24, 1.05), (0, 1.10), (.24, 1.05), (.40, .85), (.42, .55), (.36, .30)]; m.loft([[Vector((x, a, b)) for a, b in pr] for x in (-1, 0, 1)], '-', 'Leaves', closed=False)
    c = [(-.30, 0, 'white'), (-.40, .30, 'white'), (-.43, .34, 'white'), (-.36, .34, 'white')]
    for sy in (-1, 1):
        for (a, z0), (b, z1), cell in (((.31, 0), (.32, .05), 'orange'), ((.34, .05), (.41, .34), 'white'), ((.41, .34), (.34, .34), 'white')): m.add([(-1, sy * a, z0), (1, sy * a, z0), (1, sy * b, z1), (-1, sy * b, z1)], [(0, 1, 2, 3)], cell, out=(0, sy, .6))
    for sx in (-1, 1): m.add([(sx, -.31, 0), (sx, .31, 0), (sx, .41, .34), (sx, -.41, .34)], [(0, 1, 2, 3)], 'white', out=(sx, 0, 0)); m.add([(sx * .999, a, b) for a, b in pr], [tuple(range(9))], '-', 'Leaves', out=(sx, 0, 0))
    return m
def sign():
    """The club's name floats 0.14 m in front of the middle: the blue face stays flat and free."""
    m = Model('Sign_Club'); o = rrect(-1.8, .55, 1.8, 2.2, (.14, .62, .14, .62), 6); m.frame(o, (-.125, .125), .07, 'white'); i = inset(o, .06); m.slab(i, -.10, .10, 'navy', side=False)
    m.box((3.1, .012, .035), (0, -.104, .82), 'orange'); m.box((3.1, .012, .035), (0, .104, .82), 'orange')
    m.loft([[Vector((x * k, y * k2, z)) for x, y in ((-.9, -.10), (.9, -.10), (.9, .10), (-.9, .10))] for z, k, k2 in ((0, 1.15, 1.2), (.06, 1.10, 1.1), (.30, .62, .8), (.56, .75, .8))], 'charcoal', caps=(False, False)); return m
def canopy():
    """The round orange door ring: a tunnel in front of the street door (door 1.8 m wide, 2.5 m high stays free)."""
    m = Model('Canopy_Entrance'); o = [(1.4 * math.copysign(abs(math.cos(t)) ** .62, math.cos(t)), 1.35 + 1.55 * math.copysign(abs(math.sin(t)) ** .72, math.sin(t))) for t in [math.radians(-50 + 280 * k / 22) for k in range(23)]]; o = [(x, max(0, z)) for x, z in o]; o[0] = (o[0][0], 0); o[-1] = (o[-1][0], 0)
    inn = [(x * (1 - .20 / 1.4), .0 if z == 0 else 1.35 + (z - 1.35) * (1 - .20 / 1.55)) for x, z in o]; m.frame(o, (-.75, .75), .2, 'orange', closed=False, inner=inn, chamfer=.07)
    g0 = [(x * .985, z if z == 0 else 1.35 + (z - 1.35) * .985) for x, z in inn]; vv = [Vector((x, y, z)) for x, z in g0 for y in (-.60, -.52)]; k = len(g0) # a line of light inside
    for i in range(k - 1): p = [vv[2 * i], vv[2 * i + 1], vv[2 * i + 3], vv[2 * i + 2]]; c = sum(p, Vector()) / 4; m.add(p, [(0, 1, 2, 3)], 'glow', out=Vector((0, 0, 1.3)) - Vector((c.x, 0, c.z)))
    return m
def link():
    m = Model('GlassLink'); o = rrect(-1.5, 0, 1.5, 3.0, (0, .75, .75, 0), 6)
    for y0, y1 in ((-.65, -.50), (.50, .65)): m.frame(o, (y0, y1), .12, 'white', closed=False)
    A = [(x, z) for x, z in inset(o, .03, False)]; n = len(A)
    for i in range(n - 1):
        (x0, z0), (x1, z1) = A[i], A[i + 1]; high = min(z0, z1) > 2.2; c = Vector(((x0 + x1) / 2, 0, (z0 + z1) / 2 - 1.5)); m.add([(x0, -.5, z0), (x1, -.5, z1), (x1, .5, z1), (x0, .5, z0)], [(0, 1, 2, 3)], 'white' if high else '-', 'City' if high else 'Glass', c)
        if high: m.add([(x0 * .98, -.5, z0 - .05), (x1 * .98, -.5, z1 - .05), (x1 * .98, .5, z1 - .05), (x0 * .98, .5, z0 - .05)], [(0, 1, 2, 3)], 'white', out=-c)
    return m
def tree(name):
    m = Model(name); ico = ico_sphere(2); lo = ico_sphere(1)
    def crown(c, r, sc=(1, 1, 1), wob=.07, sp=ico, seed=0): V, F = sp; m.add([Vector(c) + Vector((v.x * sc[0], v.y * sc[1], v.z * sc[2])) * r * (1 + wob * math.sin(5 * v.x + 3 * v.y + seed) * math.cos(4 * v.z + 2 * v.y + seed)) for v in V], F, '-', 'Leaves')
    if name.endswith('_A'): m.tube(spline([(0, 0, 0), (.04, 0, 1.2), (-.03, .03, 2.6), (0, 0, 3.8)], 2), lambda t: .17 - .08 * t, '-', 'Bark', 6, caps=False); [crown(c, r, sc, .08, seed=i) for i, (c, r, sc) in enumerate((((0, 0, 4.55), 1.50, (1.05, 1.05, 1)), ((.85, .30, 3.95), .98, (1, 1, .85)), ((-.80, .42, 4.05), 1.02, (1, 1, .85)), ((-.05, -.85, 4.0), .95, (1.05, 1, .85))))]
    elif name.endswith('_B'):
        m.tube([(0, 0, 0), (.03, 0, 1.3), (0, 0, 2.4), (-.1, .05, 4.2)], lambda t: .16 - .07 * t, '-', 'Bark', 6, caps=False)
        for a, h, x, y in ((0, 2.0, .7, .35), (0, 2.1, -.65, -.3)): m.tube([(0, 0, h), (x * .6, y * .6, h + .5), (x, y, h + 1.2)], .06, '-', 'Bark', 5, caps=False)
        for i, (c, r, sc) in enumerate((((.15, .1, 5.35), 1.22, (1, 1, 1.0)), ((-.62, -.30, 4.15), .92, (1, 1, .85)), ((.70, .35, 3.95), .84, (1, 1, .85)))): crown(c, r, sc, .07, ico, i)
    else: # a slim column like a cypress
        m.tube([(0, 0, 0), (0, 0, 1.2)], .13, '-', 'Bark', 6, caps=False); pr = [(.0, .55), (.42, .62), (.66, 1.2), (.76, 2.1), (.72, 3.2), (.56, 4.5), (.32, 5.5), (.10, 6.05), (0, 6.15)]; n = 12
        rings = [[Vector((max(.004, r) * math.cos(TAU * j / n + i * .26) * (1 + .06 * math.sin(3 * j + i)), max(.004, r) * math.sin(TAU * j / n + i * .26), z)) for j in range(n)] for i, (r, z) in enumerate(pr)]; m.loft(rings, '-', 'Leaves')
    return m
def ico_sphere(k):
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=k, radius=1); bm.verts.index_update(); r = ([v.co.copy() for v in bm.verts], [[v.index for v in f.verts] for f in bm.faces]); bm.free(); return r
def barrier():
    """1.5 m separator: a white loop round a blue panel. The sponsor board (1.3 x 0.26 m, 0.011 m from the middle) stays in front."""
    m = Model('Barrier'); o = rrect(-.74, .07, .74, .75, (.10, .16, .10, .16), 4); m.frame(o, (-.016, .016), .035, 'white', 'White'); i = inset(o, .03); m.slab(i, -.004, .004, '-', 'Barrier', side=False)
    for sy in (-1, 1): sw = [(-.68, .135), (-.2, .115), (.25, .135), (.55, .19), (.69, .245)]; v = [(x * -sy, sy * .006, z + d) for x, z in sw for d in (0, .035)]; m.add(v, [(2 * k, 2 * k + 1, 2 * k + 3, 2 * k + 2) for k in range(4)], '-', 'White', (0, sy, 0))
    for sx in (-1, 1): m.box((.05, .34, .025), (sx * .60, 0, .0125), '-', 'Rubber', bottom=False); m.box((.035, .03, .07), (sx * .60, 0, .055), '-', 'Rubber', bottom=False)
    return m
ALL = {**{k: (lambda k=k: car(k)) for k in CARS}, 'LampPost': lamp, 'Bench_Outdoor': bench, 'BikeRack': bikes, 'Hedge_2m': hedge, 'Sign_Club': sign, 'Canopy_Entrance': canopy, 'GlassLink': link,
       'Tree_Deciduous_A': lambda: tree('Tree_Deciduous_A'), 'Tree_Deciduous_B': lambda: tree('Tree_Deciduous_B'), 'Tree_Conifer': lambda: tree('Tree_Conifer'), 'Barrier': barrier}
if __name__ == '__main__':
    a = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []; write = '--write' in a; names = [x for x in a if not x.startswith('--')] or list(ALL)
    bpy.ops.wm.read_factory_settings(use_empty=True); os.makedirs(TEX, exist_ok=True); write_palette(TEX); made = {}
    for k in names:
        m = ALL[k](); m.build(55 if k.startswith('Tree') else 42); made[k] = m; print(f'MODEL {k}: {m.tris()} triangles, {len(m.parts)} materials {list(m.parts)}')
        if write: m.export(os.path.join(MODELS, 'Equipment' if k == 'Barrier' else 'Environment', k + '.fbx'), bake=k == 'Barrier')
    from sheet import sheet; sheet([m.root for m in made.values()], os.path.join(os.path.dirname(__file__), '../work/game_street.png'))
