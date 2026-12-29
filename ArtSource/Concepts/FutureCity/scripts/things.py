"""CITY-001: cars and street objects."""
from city import *
# length, width, wheelbase, wheel radius, underside, shoulder curve (0 nose .. 1 tail), cabin start/end, roof curve, squareness of plan / side
CARS = {
    'pod':   dict(L=3.35, W=1.72, wb=2.25, r=.34, zb=.20, sh=[(0, .62), (.15, .82), (.5, .90), (.85, .92), (1, .78)], cab=(.045, .965), roof=[(0, .0), (.12, .36), (.32, .66), (.55, .72), (.8, .62), (1, .12)], p=6.0, q=3.0, roofy=(.36, .80), two=True),
    'saloon': dict(L=4.85, W=1.92, wb=3.05, r=.37, zb=.19, sh=[(0, .52), (.08, .76), (.18, .86), (.38, .85), (.7, .90), (.92, .92), (1, .74)], cab=(.20, .93), roof=[(0, .0), (.16, .24), (.36, .50), (.52, .565), (.7, .50), (.88, .24), (1, .02)], p=6.0, q=3.0, roofy=(.42, .74), two=False),
    'suv':   dict(L=4.75, W=1.98, wb=2.95, r=.41, zb=.28, sh=[(0, .72), (.08, .94), (.35, 1.02), (.7, 1.08), (.93, 1.10), (1, .92)], cab=(.17, .975), roof=[(0, .0), (.14, .32), (.28, .60), (.5, .67), (.75, .63), (.92, .44), (1, .12)], p=6.0, q=3.6, roofy=(.33, .86), two=True),
    'sport': dict(L=4.50, W=1.98, wb=2.70, r=.37, zb=.14, sh=[(0, .42), (.08, .68), (.18, .82), (.36, .75), (.55, .74), (.78, .88), (.94, .86), (1, .66)], cab=(.25, .88), roof=[(0, .0), (.2, .22), (.42, .42), (.55, .45), (.75, .34), (1, .02)], p=5.0, q=2.6, roofy=(.48, .72), two=False),
}
def curve(pts, t):
    """Smooth curve through (t, value) points."""
    n = len(pts); i = max(0, min(n - 2, next((k - 1 for k in range(1, n) if t <= pts[k][0]), n - 2))); (x0, y0), (x1, y1) = pts[i], pts[i + 1]
    def sl(k): a, b = pts[max(0, k - 1)], pts[min(n - 1, k + 1)]; return (b[1] - a[1]) / (b[0] - a[0])
    h = x1 - x0; u = max(0, min(1, (t - x0) / h)); return (2 * u ** 3 - 3 * u * u + 1) * y0 + (u ** 3 - 2 * u * u + u) * h * sl(i) + (3 * u * u - 2 * u ** 3) * y1 + (u ** 3 - u * u) * h * sl(i + 1)
def car(kind, at=(0, 0, 0), rot=0., paint='white', accent='orange', roof=None):
    """Nose along -Y."""
    s = CARS[kind]; L, W, r = s['L'], s['W'], s['r']; K, N = 64, 120
    with grab('Car_' + kind, at, rot) as g:
        def ring(t):
            u = 2 * t - 1; e = max(0, 1 - abs(u) ** s['p']) ** (1 / s['p']); hv = max(0, 1 - abs(u) ** (s['q'] * 2.2)) ** (1 / 2.2); top = curve(s['sh'], t); mid = s['zb'] + (top - s['zb']) * .55; out = []
            for j in range(K):
                c = TAU * j / K; x, z = math.cos(c), math.sin(c); waist = 1 - .035 * math.exp(-((z + .25) / .22) ** 2)     # a soft hollow along the doors
                xx = W / 2 * e * spow(x, .52 if z > 0 else .30) * waist; zz = mid + (top - mid if z > 0 else mid - s['zb']) * hv * spow(z, .60 if z > 0 else .5); out.append(Vector((xx, u * L / 2, zz)))
            return out
        T = [.5 - .5 * math.cos(math.pi * i / N) * (1 - .0004) for i in range(N + 1)]; rings = [ring(t) for t in T]; v = [p for q in rings for p in q]; f = []
        for i in range(N):
            for j in range(K): f.append((i * K + j, (i + 1) * K + j, (i + 1) * K + (j + 1) % K, i * K + (j + 1) % K))
        f += [tuple(range(K)), tuple(N * K + j for j in range(K))[::-1]]; body = fix(obj('body', v, f, paint, angle=70)); body.data.materials.append(M['charcoal'])
        for p in body.data.polygons:
            if p.center.z < s['zb'] + .115: p.material_index = 1
        axles = [(-s['wb'] / 2 - .02 * L, 1), (s['wb'] / 2 - .02 * L, 1)]
        cut = [cyl(r * 1.13, .62, (sx * W / 2, y, r), 'dark', axis='X', seg=64) for y, _ in axles for sx in (-1, 1)]
        for c in cut:
            m = body.modifiers.new('arch', 'BOOLEAN'); m.object = c; m.operation = 'DIFFERENCE'; m.solver = 'EXACT'; m.material_mode = 'TRANSFER' if hasattr(m, 'material_mode') else m.material_mode
        bpy.context.view_layer.update(); me = bpy.data.meshes.new_from_object(body.evaluated_get(bpy.context.evaluated_depsgraph_get())); body.modifiers.clear(); body.data = me
        for c in cut: bpy.data.objects.remove(c)
        # cabin: one dark glass bubble with a painted roof panel
        a, b = s['cab']; cv, cf, CN = [], [], 90
        for i in range(CN + 1):
            q = .5 - .5 * math.cos(math.pi * i / CN); t = a + (b - a) * q; u = 2 * q - 1; h = max(.004, curve(s['roof'], q)); z0 = curve(s['sh'], t) - .13; e = max(0, 1 - abs(u) ** 3.4) ** (1 / 3.4); w = W / 2 * .895 * (.12 + .88 * e)
            for j in range(33):
                c = math.pi * j / 32; x, z = math.cos(c), math.sin(c); zz = spow(z, .62); tumble = 1 - .27 * zz ** 1.5; cv.append(Vector((w * spow(x, .55) * tumble, (2 * t - 1) * L / 2, z0 + (h + .13) * zz)))
        for i in range(CN):
            for j in range(32): cf.append((i * 33 + j, (i + 1) * 33 + j, (i + 1) * 33 + j + 1, i * 33 + j + 1))
        cab = fix(obj('cabin', cv, cf, 'carglass', angle=80)); cab.data.materials.append(M[roof or paint]); cab.data.materials.append(M['charcoal'])
        y0, y1 = [(2 * (a + (b - a) * q) - 1) * L / 2 for q in s['roofy']]
        for k, p in enumerate(cab.data.polygons):
            j = k % 32; y = p.center.y
            if y0 < y < y1 and 7 <= j <= 24: p.material_index = 1
        cab.scale = (1.0, 1, 1)
        for sx in (-1, 1): # slim pillar behind the front door
            y = L * .045; i = min(range(CN + 1), key=lambda i: abs(cv[i * 33].y - y)); path = [cv[i * 33 + (j if sx > 0 else 32 - j)] * 1.0 + Vector((sx * .004, 0, .002)) for j in range(1, 9)]; tube(path, .022, 'charcoal')
        for yy in (y0 + .02,): pass
        # lights: one line right across nose and tail
        jl, jr = 5, K // 2 - 5; n1 = next(i for i, t in enumerate(T) if t > .105); n2 = next(i for i, t in enumerate(T) if t > .925)
        def line(rows, m, rad):
            q = [rings[i][jl] for i in rows] + [rings[i][jr] for i in rows[::-1]]; q = [x for k, x in enumerate(q) if k == 0 or (x - q[k - 1]).length > .004]; tube(q, rad, m)
        line(list(range(n1, 2, -1)), 'glow', .020); line(list(range(n2, N - 2)), 'red', .020)
        for t in ([.47, .66] if L > 4 else [.60]): # door gaps
            i = min(range(N + 1), key=lambda i: abs(T[i] - t))
            for a0, a1 in ((K - 9, K + 13), (K // 2 - 13, K // 2 + 9)): tube([rings[i][j % K] for j in range(a0, a1)], .0045, 'dark')
        i0, i1 = [min(range(N + 1), key=lambda i: abs(T[i] - t)) for t in (.30, .70)]
        for j in (K - 7, K // 2 + 7): tube([rings[i][j] + Vector((math.copysign(.004, rings[i][j].x), 0, 0)) for i in range(i0, i1 + 1)], .013, accent) # accent line along the sill
        for y, _ in axles: # wheels: turbine discs
            for sx in (-1, 1):
                x = sx * (W / 2 - .135); wx = .225; cyl(r, wx, (x, y, r), 'rubber', axis='X', seg=64, bevel=.035); fx = x + sx * (wx / 2 + .002); cyl(r * .74, .02, (fx, y, r), 'metal', axis='X', seg=64, bevel=.006); cyl(r * .66, .02, (fx + sx * .004, y, r), 'dark', axis='X', seg=64)
                for k in range(5): an = TAU * k / 5 + .3; q = box((.018, r * .60, r * .20), (fx + sx * .012, y + math.cos(an) * r * .36, r + math.sin(an) * r * .36), 'metal', .006); q.rotation_euler.x = an + .18
                cyl(r * .17, .03, (fx + sx * .014, y, r), accent, axis='X', seg=32, bevel=.006); cyl(r * 1.10, .30, (sx * (W / 2 - .30), y, r), 'dark', axis='X', seg=48)
        ym = (2 * (a + (b - a) * .17) - 1) * L / 2
        for sx in (-1, 1): # camera mirrors
            z = curve(s['sh'], ym / L + .5) + .03; ball(.075, (sx * (W / 2 + .045), ym, z + .05), paint, (1.15, .62, .55), 20); tube([(sx * (W / 2 - .12), ym + .03, z - .02), (sx * (W / 2 + .02), ym + .01, z + .035)], .016, 'dark')
    return g.e

# ------------------------------------------------------------------ street objects (each stands on z = 0, front along -Y)
def lamp(at=(0, 0, 0), rot=0., h=5.6, accent='orange'):
    """A stem that swings into an open ring of light."""
    with grab('Lamp', at, rot) as g:
        p = [(0, 0, 0), (0, 0, h * .5), (0, .02, h * .72), (0, -.18, h * .88), (0, -.60, h * .97)]; q = [Vector(x) for x in p]; s = []
        for i in range(len(q) - 1):
            a, b, c, d = q[max(0, i - 1)], q[i], q[i + 1], q[min(len(q) - 1, i + 2)]
            for k in range(12): t = k / 12; s.append(.5 * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
        tube(s + [q[-1]], .07, 'white', rfn=lambda t: 1.15 - .45 * t); cyl(.17, .07, (0, 0, .035), 'charcoal', bevel=.02); cyl(.088, .16, (0, 0, 1.0), accent, bevel=.02)
        torus(.42, .055, (0, -.98, h * .975), 'white', squash=.8); torus(.42, .026, (0, -.98, h * .975 - .042), 'glow')
    return g.e
def bench(at=(0, 0, 0), rot=0., L=2.4, accent='orange'):
    """A loop: seat and back are one ribbon."""
    with grab('Bench', at, rot) as g:
        prof = [(-.30, .42), (.0, .40), (.20, .42), (.31, .52), (.37, .72), (.41, .86)]; P = []
        for i in range(len(prof) - 1):
            a, b, c, d = [Vector(prof[max(0, min(len(prof) - 1, i + k))]) for k in (-1, 0, 1, 2)]
            for k in range(8): t = k / 8; P.append(.5 * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
        P.append(Vector(prof[-1])); n = len(P); v, f = [], []
        for x in (-L / 2, L / 2):
            for i, p in enumerate(P):
                d = (P[min(n - 1, i + 1)] - P[max(0, i - 1)]).normalized(); q = Vector((-d.y, d.x)) * .03
                v += [(x, *(p + q)), (x, *(p - q))]
        for i in range(n - 1): a, b = 2 * i, 2 * n + 2 * i; f += [(a, a + 2, b + 2, b), (a + 1, b + 1, b + 3, a + 3), (a, a + 1, a + 3, a + 2), (b, b + 2, b + 3, b + 1)]
        f += [(0, 2 * n, 2 * n + 1, 1), (2 * n - 2, 2 * n - 1, 4 * n - 1, 4 * n - 2)]; fix(obj('seat', v, f, 'wood', angle=40))
        for sx in (-1, 1): # round white side loops
            o = band(rounded(.86, .84, .30, 90), -.045, .045, 'white', thick=.075, soft=.6); o.rotation_euler = (math.pi / 2, 0, math.pi / 2); o.location = (sx * (L / 2 + .02), .06, .43)
        box((L - .3, .05, .03), (0, .02, .355), accent, .01)
    return g.e
def planter(at=(0, 0, 0), rot=0., a=1.3, b=.8, h=.55, plant='tree', color='white', accent='orange', seed=1, kind='round', scale=.75):
    with grab('Planter', at, rot) as g:
        L = superell(a, b, 2.6, 96); wall(L, .06, h, color, lean=lambda t: .12); band(off(L, .12), h - .05, h + .05, color, thick=.12, soft=.7); band(L, .0, .075, accent, thick=.02, soft=.6, out=-.03); plate(off(L, .05), h - .06, 'soil', .02)
        shrubs(off(L, -.08), h - .08, h=.42, seed=seed)
    if plant == 'tree': t = tree(kind, (0, 0, h - .1), scale); t.parent = g.e
    return g.e
def bikes(at=(0, 0, 0), rot=0., n=4):
    with grab('Bikes', at, rot) as g:
        for i in range(n): o = torus(.40, .032, ((i - (n - 1) / 2) * .75, 0, .40), ('orange', 'white', 'blue', 'white', 'teal')[i % 5], axis='X', seg=48)
        box(((n - 1) * .75 + .6, .16, .05), (0, 0, .025), 'charcoal', .02)
    return g.e
def charger(at=(0, 0, 0), rot=0., accent='teal'):
    with grab('Charger', at, rot) as g:
        o = band(rounded(.42, 1.55, .20, 90), -.09, .09, 'white', thick=.10, soft=.6); o.rotation_euler.x = math.pi / 2; o.location = (0, 0, .82)
        L = rounded(.36, 1.49, .17, 80); p = plate(L, .05, 'charcoal', .10); p.rotation_euler.x = math.pi / 2; p.location = (0, 0, .82); torus(.085, .014, (0, -.058, 1.22), 'glowT' if accent == 'teal' else 'glowO', axis='Y', seg=40)
        tube([(.10, -.10, 1.0), (.30, -.20, .8), (.27, -.16, .35), (.12, -.12, .22), (.12, -.07, .5)], .017, 'dark'); box((.5, .34, .05), (0, 0, .025), 'charcoal', .02)
    return g.e
def totem(at=(0, 0, 0), rot=0., s='TABLE TENNIS', h=3.6, color='blue', accent='orange'):
    """Club sign: a leaning fin with a glowing ball."""
    with grab('Totem', at, rot) as g:
        o = band(rounded(1.15, h, [.55, .12, .12, .12], 110), -.12, .12, color, thick=.12, soft=.6); o.rotation_euler.x = math.pi / 2; o.location = (0, 0, h / 2 + .05); p = plate(rounded(1.1, h - .05, [.52, .1, .1, .1], 110), .10, color, .2); p.rotation_euler.x = math.pi / 2; p.location = (0, 0, h / 2 + .05)
        ball(.27, (.12, -.16, h - .55), 'glowO'); t = text(s, (-.12, -.16, h * .40), .33, 'white', rot=(90, -90, 0), depth=.02)
        box((1.5, .6, .08), (0, 0, .04), 'charcoal', .03)
    return g.e
def bollard(at, accent='orange'):
    with grab('Bollard', at) as g: cyl(.085, .75, (0, 0, .375), 'white', bevel=.03); torus(.078, .02, (0, 0, .62), 'glowO' if accent == 'orange' else 'glowT', seg=32)
    return g.e
def bat(at, rot=0., size=1.0, face='orange', tilt=0.):
    """Table tennis bat as a sculpture."""
    with grab('Bat', at, rot, size) as g:
        L = superell(1.0, 1.08, 2.15, 200, (0, 2.5)); clip = lambda P: [Vector((p.x, max(p.y, 1.80), 0)) for p in P]
        for z0, z1, m, P in ((-.06, .06, 'wood', L), (.06, .15, face, clip(off(L, -.035))), (-.15, -.06, 'charcoal', clip(off(L, -.035)))): q = plate(P, z1, m, z1 - z0); q.rotation_euler.x = math.pi / 2
        for y in (-.12, .12): box((.34, .15, 1.45), (0, y, .78), 'beige', .07)
        box((.34, .12, 1.5), (0, 0, .80), 'wood', .02); q = plate([Vector(p) for p in ((-.17, 1.2, 0), (.17, 1.2, 0), (.55, 1.72, 0), (-.55, 1.72, 0))], .06, 'wood', .12); q.rotation_euler.x = math.pi / 2; tube([(.9, 0, 3.1), (1.25, -.05, 3.5), (1.5, -.1, 3.52)], .02, 'metal'); ball(.24, (1.6, -.1, 3.5), 'white')
    g.e.rotation_euler.y = math.radians(tilt); return g.e
