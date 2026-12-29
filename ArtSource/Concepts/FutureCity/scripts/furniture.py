"""CITY-001: furniture and indoor parts. Fronts face -Y, floor z = 0."""
from buildings import *
def open_band(P, z0, z1, mt, thick=.2, soft=.45, k=16):
    """A soft upright ribbon along an open plan line (sofa backs, counters, walls)."""
    P = [Vector((p[0], p[1], 0)) for p in P]; n = len(P); v, f = [], []; h = z1 - z0; b = min(.42 * thick, .10, h * .42); prof = []
    for sx, sz, a0 in ((1, 1, 0), (-1, 1, 1), (-1, -1, 2), (1, -1, 3)): prof += [(sx * (thick / 2 - b) + b * math.cos(math.pi / 2 * (a0 + q / 4)), sz * (h / 2 - b) + b * math.sin(math.pi / 2 * (a0 + q / 4))) for q in range(5)]
    m = len(prof); rows = [(0, 1 - b / thick * 2, 1 - b / h * 2, 0)] + [(i, 1, 1, 0) for i in range(n)] + [(n - 1, 1 - b / thick * 2, 1 - b / h * 2, 0)]
    rows[0:1] = [(0, 1 - 2 * b / thick * (1 - math.sin(a)), 1 - 2 * b / h * (1 - math.sin(a)), -b * math.cos(a)) for a in (0, .5, 1.0)]; rows[-1:] = [(n - 1, 1 - 2 * b / thick * (1 - math.sin(a)), 1 - 2 * b / h * (1 - math.sin(a)), b * math.cos(a)) for a in (1.0, .5, 0)]
    for i, kx, kz, e in rows:
        d = (P[min(n - 1, i + 1)] - P[max(0, i - 1)]).normalized(); q = Vector((d.y, -d.x, 0)); v += [P[i] + d * e + q * (x * kx) + Vector((0, 0, (z0 + z1) / 2 + z * kz)) for x, z in prof]
    for r in range(len(rows) - 1): f += [(r * m + c, r * m + (c + 1) % m, (r + 1) * m + (c + 1) % m, (r + 1) * m + c) for c in range(m)]
    f += [tuple(range(m)), tuple((len(rows) - 1) * m + c for c in range(m))[::-1]]; return fix(obj('ribbon', v, f, mt, angle=50))
def arc(r, a0, a1, n=40, c=(0, 0)): return [(c[0] + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)), c[1] + r * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]
def sofa(at=(0, 0, 0), rot=0., r=2.0, span=110, fab='fabricB', accent='orange', cushions=('fabricO', 'fabricW', 'fabricT')):
    """Curved sofa, hollow side to -Y."""
    with grab('Sofa', at, rot) as g:
        a0, a1 = 90 - span / 2, 90 + span / 2; c = (0, -r); open_band(arc(r - .42, a0, a1, c=c), .16, .44, fab, .84); open_band(arc(r + .04, a0 - 1, a1 + 1, c=c), .16, .82, fab, .24); open_band(arc(r - .40, a0 + 1, a1 - 1, c=c), .05, .15, accent, .62)
        for i, q in enumerate((.12, .5, .88)): a = math.radians(a0 + (a1 - a0) * q); b = box((.44, .15, .42), ((r - .20) * math.cos(a), c[1] + (r - .20) * math.sin(a), .64), cushions[i % len(cushions)], .07, math.degrees(a) - 90, tilt=(math.radians(-14), 0))
    return g.e
def shell_chair(at=(0, 0, 0), rot=0., fab='fabricO', s=1.0):
    """Egg-like armchair on a turning foot."""
    with grab('Chair', at, rot, s) as g:
        L = superell(.40, .38, 2.3, 72, (0, -.02)); band(L, .30, .46, fab, thick=.02); plate(off(L, .02), .47, fab, .16)
        n = 72; O = superell(.44, .42, 2.4, n); w = lambda t: .5 * (1 + math.cos(TAU * (t - .25))); band(O, .30, lambda t: .46 + .56 * w(t) ** 1.4, 'white', out=lambda t: .04 + .05 * w(t), thick=.09, soft=.8); band(O, .33, lambda t: .45 + .53 * w(t) ** 1.4, fab, out=lambda t: -.005 + .05 * w(t), thick=.07, soft=.8)
        cyl(.035, .28, (0, 0, .16), 'metal'); cyl(.27, .03, (0, 0, .015), 'metal', bevel=.01)
    return g.e
def stool(at=(0, 0, 0), rot=0., fab='fabricO', h=.46, back=True):
    with grab('Stool', at, rot) as g:
        cyl(.21, .07, (0, 0, h), fab, bevel=.03); cyl(.215, .03, (0, 0, h - .05), 'white', bevel=.01); tube([(0, 0, .02), (0, 0, h - .05)], .05, 'white', rfn=lambda t: 1.5 - .9 * math.sin(math.pi * min(1, t * .8 + .1))); cyl(.20, .025, (0, 0, .012), 'white', bevel=.01)
        if back: open_band(arc(.22, 35, 145), h + .10, h + .34, 'white', .05); [tube([(.20 * x, .12, h - .02), (.19 * x, .18, h + .2)], .012, 'metal') for x in (-.7, .7)]
    return g.e
def cafe_table(at=(0, 0, 0), rot=0., r=.42, h=.74, top='white', accent='orange'):
    with grab('CafeTable', at, rot) as g:
        cyl(r, .035, (0, 0, h), top, bevel=.015, seg=72); torus(r - .005, .012, (0, 0, h - .012), accent, seg=72); tube([(0, 0, .02), (0, 0, h - .02)], .10, 'white', seg=32, rfn=lambda t: 2.0 - 2.9 * t + 2.2 * t * t); cyl(.23, .02, (0, 0, .01), 'white', seg=48)
        for a in (.8, 3.6): cyl(.036, .09, (r * .5 * math.cos(a), r * .5 * math.sin(a), h + .062), 'orange' if a < 2 else 'white', r2=.042, seg=24)
    return g.e
def low_table(at=(0, 0, 0), a=.62, b=.42, h=.34, top='wood'):
    with grab('LowTable', at) as g: L = smooth_loop([(a, 0), (.3 * a, b), (-.8 * a, .7 * b), (-a, -.5 * b), (0, -.8 * b)], 80); plate(L, h, top, .045); [cyl(.045, h - .04, (x * a, y * b, (h - .04) / 2), 'white', r2=.03) for x, y in ((.55, .1), (-.55, .3), (-.3, -.5))]
    return g.e
def counter(at=(0, 0, 0), rot=0., P=None, h=1.08, accent='orange', front='white', word=None):
    """Reception or bar: a white wave with a light line and a wooden top. The front is the outer side."""
    with grab('Counter', at, rot) as g:
        P = P or arc(3.2, 235, 305, c=(0, 2.4)); open_band(P, .10, h - .06, front, .55); open_band(P, .0, .09, 'glowO' if accent == 'orange' else 'glowT', .42); open_band(P, h - .05, h, 'wood', .72)
        n = len(P); Q = [Vector((*p, 0)) for p in P]
        for i in range(1, n - 1, 1):
            d = (Q[i + 1] - Q[i - 1]).normalized(); q = Vector((d.y, -d.x, 0)); p = Q[i] + q * .285; box((.045, .035, h - .42), (p.x, p.y, h / 2 + .02), accent, .012, math.degrees(math.atan2(d.y, d.x)))
    return g.e
def lockers(at=(0, 0, 0), rot=0., n=6, h=1.95, cols=('white', 'orange', 'white', 'blue', 'white', 'teal')):
    """Rounded doors in one soft frame."""
    with grab('Lockers', at, rot) as g:
        W = n * .44 + .16; L = rounded(W, h, .22, 120); o = band(L, -.25, .25, 'white', thick=.12, soft=.5); o.rotation_euler.x = math.pi / 2; o.location = (0, 0, h / 2 + .06); box((W - .1, .4, h - .1), (0, .03, h / 2 + .06), 'charcoal', .05)
        for i in range(n):
            for k in range(2): x = -W / 2 + .30 + i * .44; z = .06 + h * (.27 + .46 * k); q = plate(rounded(.40, h * .43, .10, 60), .012, cols[(i + k * 3) % len(cols)], .03); q.rotation_euler.x = math.pi / 2; q.location = (x, -.19, z); cyl(.035, .02, (x + .12, -.205, z), 'metal', axis='Y', seg=24)
    return g.e
def pendant(at, r=.55, mt='white', drop=.9, accent='glow'):
    with grab('Pendant', at) as g: torus(r, .05, (0, 0, 0), mt); torus(r, .028, (0, 0, -.036), accent); [tube([(r * math.cos(a), r * math.sin(a), .03), (0, 0, drop)], .006, 'charcoal', seg=6) for a in (0, 2.1, 4.2)]
    return g.e
def arch_window(at, w=3.2, h=3.4, rot=0., color='white', depth=.42, r=None, accent=None, mull=1):
    """Rounded window in a deep soft frame; stands in the wall plane y = 0. at = middle of its foot."""
    with grab('Window', at, rot) as g:
        L = rounded(w, h, r or min(w, h) * .28, 140); o = band(L, -depth / 2, depth / 2, color, thick=.20, soft=.5); o.rotation_euler.x = math.pi / 2; o.location = (0, 0, h / 2); p = plate(off(L, -.04), 0, 'clear', .015); p.rotation_euler.x = math.pi / 2; p.location = (0, 0, h / 2)
        for i in range(1, mull + 1): x = -w / 2 + w * i / (mull + 1); box((.05, .09, h - .1), (x, 0, h / 2), 'charcoal', .01)
        if accent: q = band(off(L, .13), -.05, .05, accent, thick=.045); q.rotation_euler.x = math.pi / 2; q.location = (0, -depth / 2 + .03, h / 2)
    return g.e
def wall_with(x0, x1, h, holes, mt, thick=.24, y=0., axis='X', z0=0.):
    """Straight wall with rounded openings [(x, foot z, w, h, r)] cut out."""
    b = box((x1 - x0, thick, h), ((x0 + x1) / 2, y, z0 + h / 2), mt, 0) if axis == 'X' else box((thick, x1 - x0, h), (y, (x0 + x1) / 2, z0 + h / 2), mt, 0); cs = []
    for x, z, w, hh, r in holes:
        c = plate(rounded(w, hh, r, 80), .6, mt, 1.2); c.rotation_euler = (math.pi / 2, 0, 0) if axis == 'X' else (math.pi / 2, 0, math.pi / 2); c.location = (x, y, z + hh / 2) if axis == 'X' else (y, x, z + hh / 2); m = b.modifiers.new('hole', 'BOOLEAN'); m.object = c; m.operation = 'DIFFERENCE'; m.solver = 'EXACT'; cs.append(c)
    bpy.context.view_layer.update(); me = bpy.data.meshes.new_from_object(b.evaluated_get(bpy.context.evaluated_depsgraph_get())); b.modifiers.clear(); b.data = me; me.shade_flat()
    for c in cs: bpy.data.objects.remove(c)
    return b
def rib_panel(at, w, h, rot=0., mt='white', step=.16, wave=.10, phase=0.):
    """Wall relief: upright ribs whose depth runs in a wave."""
    with grab('Ribs', at, rot) as g:
        for i in range(int(w / step)): x = -w / 2 + step * (i + .5); d = .07 + wave * (.5 + .5 * math.sin(i * .33 + phase)); hh = h * (.80 + .20 * math.sin(i * .16 + phase)); box((step * .62, d, hh), (x, -d / 2, hh / 2), mt, .025)
    return g.e
def separator(at, rot=0., color='orange', L=1.98, h=.72):
    """Court surround: rounded white panel with a sweeping colour field."""
    with grab('Separator', at, rot) as g:
        R = rounded(L, h - .10, .16, 80); o = band(R, -.022, .022, 'white', thick=.045, soft=.7); o.rotation_euler.x = math.pi / 2; o.location = (0, 0, h / 2 + .08); p = plate(off(R, -.01), .012, color, .024); p.rotation_euler.x = math.pi / 2; p.location = (0, 0, h / 2 + .08)
        n = 24; T = [(-L / 2 + .16 + (L * .62) * i / n) for i in range(n + 1)]; v = [(x, 0, h / 2 + .08 - .27 * 1) for x in T] + [(x, 0, h / 2 + .08 - .27 + .40 * (1 - i / n) ** 1.8) for i, x in enumerate(T)]
        for y in (-.016, .016): obj('sweep', [(a, y, c) for a, _, c in v], [(i, i + 1, n + 2 + i, n + 1 + i) for i in range(n)], 'white', smooth=False)
        for x in (-L / 2 + .3, L / 2 - .3): box((.07, .34, .05), (x, 0, .025), 'charcoal', .02); box((.05, .05, .1), (x, 0, .07), 'charcoal', .01)
    return g.e
def screen(at, rot=0., w=4.2, h=2.3, title='SPIN CENTRAL', sub='Tonight 19:00 · Club league'):
    with grab('Screen', at, rot) as g:
        L = rounded(w, h, .3, 100); o = band(L, -.10, .10, 'white', thick=.12); o.rotation_euler.x = math.pi / 2; o.location = (0, 0, h / 2); p = plate(L, .03, 'navy', .06); p.rotation_euler.x = math.pi / 2; p.location = (0, 0, h / 2)
        text(title, (0, -.05, h * .62), w * .105, 'glow', depth=.005, bevel=0); text(sub, (0, -.05, h * .40), w * .048, 'glowO', depth=.005, bevel=0); ball(.12, (-w * .36, -.06, h * .22), 'glowO', (1, .2, 1)); tube([(-w * .33 + w * .7 * t, -.05, h * .22 + .35 * math.sin(math.pi * t) * h * .3) for t in [i / 30 for i in range(31)]], .012, 'glowT', seg=6)
    return g.e
