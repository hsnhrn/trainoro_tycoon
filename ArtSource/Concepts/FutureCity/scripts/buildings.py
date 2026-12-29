"""CITY-001: buildings. Fronts face -Y, ground z = 0."""
from things import *
def by(L, fn): n = len(L); return lambda t: fn(L[int(round(t * n)) % n].x, L[int(round(t * n)) % n].y)
def sm(a, b, x): u = max(0, min(1, (x - a) / (b - a))); return u * u * (3 - 2 * u)
def loop_unit(w, h, d, at, color='white', r=.8, thick=.35, glassm='glass', back='beige', rot=0., lit=True):
    """A rounded picture frame with glass: the building block of houses and small clubs. at = middle of the front foot."""
    with grab('Unit', at, rot) as g:
        L = rounded(w - thick, h - thick, r, 120); o = band(L, 0, d, color, thick=thick, soft=.3); o.rotation_euler.x = math.pi / 2; o.location = (0, d, h / 2)
        I = off(L, -thick / 2 + .02); p = plate(I, 0, glassm, .02); p.rotation_euler.x = math.pi / 2; p.location = (0, .38, h / 2); q = plate(I, 0, back, .05); q.rotation_euler.x = math.pi / 2; q.location = (0, d * .75, h / 2)
        k = max(1, int(w / 1.7))
        for i in range(1, k): x = -w / 2 + w * i / k; box((.06, .10, h - thick * 2), (x, .38, h / 2), 'charcoal', .01)
        if lit: box((w * .7, .08, .05), (0, d * .5, h - thick - .12), 'warm', .01)
    return g.e
def slabs(L0, floors, fh, var, twist=0., mt='white', glassm='glass', green=None, edge=.5, inset=1.0, shrink=None, accent=None, at=(0, 0, 0), rot=0., top=True):
    """Tower of flowing floor ribbons; var(t, floor) = how far the edge swings out."""
    with grab('Tower', at, rot) as g:
        for i in range(floors + 1):
            s = shrink(i / floors) if shrink else 1; R = Matrix.Rotation(math.radians(twist * i), 3, 'Z'); L = [R @ (p * s) for p in L0]; z = i * fh; out = lambda t, i=i: var(t, i)
            E = off(L, out); band(E, z - .32, z + .28, accent if accent and i % 5 == 3 else mt, thick=edge, soft=.45, k=12); plate(E, z + .1, 'light', .3)
            if i < floors: W = off(L, -inset); wall(W, z, z + fh, glassm); fins(W, z + .1, z + fh - .1, 'charcoal', 1.8, (.05, .12)); core = off(L, -inset - 3.2); wall(core, z, z + fh, 'sand')
            if green and i and i % green == 0:
                E2 = off(E, -.45); n = len(E2); a = (i * 37) % n; seg = [E2[(a + k) % n] for k in range(n // 3)]; N2 = normals(E2); inner = [E2[(a + k) % n] - N2[(a + k) % n] * .55 for k in range(n // 3)]; shrubs(seg + inner[::-1], z + .2, h=.8, dens=26, size=.2, seed=i)
        if top: H = floors * fh; band(off(L, -1.2), H, H + 1.6, mt, thick=.4); plate(off(L, -1.2), H + 1.2, 'grass', .1)
    return g.e
def portal(at, r=2.1, color='orange', rot=0., depth=1.4):
    """Round entrance ring with glass doors."""
    with grab('Portal', at, rot) as g:
        L = superell(r, r, 2, 96); o = band(L, -depth / 2, depth / 2, color, thick=.42, soft=.45); o.rotation_euler.x = math.pi / 2; o.location = (0, 0, r * .80)
        q = band(off(L, -.24), -.03, .03, 'glow', thick=.05); q.rotation_euler.x = math.pi / 2; q.location = (0, -depth / 2 + .12, r * .80)
        p = plate(off(L, -.15), 0, 'clear', .02); p.rotation_euler.x = math.pi / 2; p.location = (0, .1, r * .80)
        for x in (-1.1, 0, 1.1): box((.07, .12, r * 1.55), (x * r / 2.1, .1, r * .80), 'charcoal', .01)
        for x in (-.16, .16): cyl(.025, .9, (x, -.03, 1.1), 'metal')
        box((r * 2.1, depth + 1.2, .10), (0, -.2, .05), 'light', .03)
    return g.e
def hall_inside(w, d, h, floor='blue', tables=()):
    """What shows through the glass."""
    ground((w, d), floor, .06); box((w * .92, .3, h * .8), (0, d * .30, h * .4), 'sand', .1)
    l = bpy.data.lights.new('hall', 'AREA'); l.energy = 5200; l.shape = 'RECTANGLE'; l.size = w * .85; l.size_y = d * .8; l.color = (1, .88, .72); o = bpy.data.objects.new('hall', l); bpy.context.scene.collection.objects.link(o); o.location = (0, 0, h - .7); o.visible_camera = False; o.visible_glossy = False
    for i in range(int(w // 5)): x = -w / 2 + 3 + i * 5; box((2.8, .5, .10), (x, 0, h - .5), 'warm', .05); torus(1.1, .06, (x, -d * .28, h - 1.4), 'warm')
    for x, y in tables: table((x, y, .06), 90)
def city_club(name='SPIN CENTRAL', w=33., d=21., h=8.5):
    """The large city hall (30 x 18 m inside): a glass body wrapped by two white waves, a lounge ball in the corner."""
    L = rounded(w, d, [6, 6, 8.5, 5], 260); wall(off(L, -.9), 0, h, 'glass'); fins(off(L, -.9), 0, h, 'white', 1.5, (.07, .22)); band(off(L, -.9), 0, .45, 'charcoal', thick=.35); hall_inside(w - 4, d - 4, h, tables=((-9, -4), (-3, -4), (3, -4), (9, -4)))
    lo = by(L, lambda x, y: 5.4 - 3.7 * sm(4, 15, x) + 1.0 * sm(-5, -16, x)); hi = by(L, lambda x, y: 7.0 - 1.2 * sm(4, 15, x) + 1.4 * sm(-5, -16, x)); band(L, lo, hi, 'shell', out=.25, thick=1.0, soft=.5)
    band(L, by(L, lambda x, y: 5.15 - 3.72 * sm(4, 15, x) + 1.0 * sm(-5, -16, x)), by(L, lambda x, y: 5.40 - 3.68 * sm(4, 15, x) + 1.0 * sm(-5, -16, x)), 'orange', out=.18, thick=.75, soft=.5)
    lo2 = by(L, lambda x, y: h - .2 + 1.0 * sm(-2, 14, x) + .3 * math.sin(x * .25)); band(L, lo2, lambda t: lo2(t) + 1.15, 'shell', out=.75, thick=1.5, soft=.5); wall(off(L, -.4), h - .6, h + 1.4, 'charcoal'); plate(off(L, -.2), h + .7, 'grass', .2)
    for x, y, r in ((-9, 2, 2.6), (-1, 3, 2.0), (6, 2, 2.6)): q = ball(r, (x, y, h + .5), 'glassD', (1, 1, .42)); torus(r, .16, (x, y, h + .75), 'white')
    B = (13.2, -8.2, 6.6); ball(4.5, B, 'white', seg=72); torus(4.52, .10, B, 'orange'); 
    for a in (-.62, .62): q = torus(4.52 * math.cos(a), .035, (B[0], B[1], B[2] + 4.52 * math.sin(a)), 'grey')
    q = band(superell(4.56, 4.56, 2, 160), B[2] - 1.35, B[2] + 1.35, 'glassD', thick=.12, name='lounge window'); q.location = (B[0], B[1], 0)
    tube([(B[0], B[1], 0), (B[0], B[1], 2.6)], 1.5, 'white', seg=48, rfn=lambda t: 1.25 - .3 * math.sin(math.pi * t))
    portal((-4.5, -d / 2 - .15, 0), 2.5); text(name, (-4.5, -d / 2 - 1.15, 6.45), 1.25, 'navy', depth=.12, spacing=1.08)
def street_life(items, seed=3):
    for who, pose, x, y, r in items: person(who, pose, (x, y, .14), r)
def shell_tower(at, H=74., R=10.5, twist=.035, accent='orange', rot=0., flat=1.):
    """A leaf of white ribs round dark glass."""
    with grab('Shell tower', at, rot) as g:
        prof = lambda q: R * (math.sin(math.pi * (.22 + .72 * q)) ** .8)
        for a in range(30): tube([(prof(q / 24) * math.cos(TAU * a / 30 + q * twist), flat * prof(q / 24) * math.sin(TAU * a / 30 + q * twist), H * q / 24) for q in range(25)], .30, 'white', seg=8)
        n = int(H / 3.7)
        for q in range(n): a, b = prof(q / n), prof((q + 1) / n); band(superell(a * .95, flat * a * .95, 2, 60), H * q / n, H * q / n + .3, accent if q % 6 == 5 else 'charcoal', thick=.3); wall(superell(a * .92, flat * a * .92, 2, 60), H * q / n, H * (q + 1) / n, 'glassD', lean=.92 * (b - a))
        cyl(4 * flat, H * .8, (0, 0, H * .4), 'sand')
    return g.e
