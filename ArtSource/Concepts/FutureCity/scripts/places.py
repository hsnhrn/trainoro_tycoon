"""CITY-001: one club building per kind of place. Middle at 0,0; front to -Y."""
from furniture import *
def small_club(name='FIRST SERVE', side=True):
    """Village / first hall, 14 x 10 m inside: a low pebble with a planted roof whose edge curls down to the ground."""
    L = rounded(16.4, 12.2, [4.6, 3.2, 3.4, 4.6], 240); G = off(L, -.7); wall(G, 0, 3.7, 'glass'); fins(G, 0, 3.7, 'wood', .62, (.07, .20), keep=lambda p, t: p.x > -2.5 or p.y > 2.5); fins(G, 0, 3.7, 'white', 1.7, (.06, .12), keep=lambda p, t: p.x <= -2.5 and p.y <= 2.5); band(G, 0, .4, 'white', thick=.34)
    dn = lambda x, y: sm(3.2, 8.0, x) * sm(-4.5, 5.0, y)
    lo = by(L, lambda x, y: 3.35 + .75 * sm(0, -8, x) - 3.35 * dn(x, y)); hi = by(L, lambda x, y: 4.75 + .95 * sm(0, -8, x) - .2 * dn(x, y)); band(L, lo, hi, 'shell', out=.25, thick=.85, soft=.5); band(L, by(L, lambda x, y: 3.15 + .75 * sm(0, -8, x) - 3.15 * dn(x, y)), by(L, lambda x, y: 3.38 + .75 * sm(0, -8, x) - 3.30 * dn(x, y)), 'orange', out=.20, thick=.62, soft=.5)
    A = off(L, -.15); n = len(A); v = [p + Vector((0, 0, hi(i / n) - .25)) for i, p in enumerate(A)] + [Vector((p.x * .5, p.y * .5, 5.05 + .5 * sm(0, -8, p.x))) for p in A] + [Vector((0, 0, 5.35))]; obj('roof', v, [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)] + [(n + i, n + (i + 1) % n, 2 * n) for i in range(n)], 'grass')
    shrubs(off(L, -2.0), 5.0, h=.35, dens=16, size=.13, seed=4)
    for x, y in ((-2.6, .8), (2.4, .6)): ball(1.15, (x, y, 5.2), 'glassD', (1, 1, .55)); torus(1.17, .12, (x, y, 5.3), 'white')
    box((13, 9.6, .06), (0, 0, .05), 'blue', 0); box((12, .2, 3), (0, 4.6, 1.6), 'sand', .05); table((-2.6, -.6, .08), 90); table((1.8, -.6, .08), 90)
    l = bpy.data.lights.new('in', 'AREA'); l.energy = 900; l.size = 10; l.color = (1, .86, .68); o = bpy.data.objects.new('in', l); bpy.context.scene.collection.objects.link(o); o.location = (0, 0, 3.4); o.visible_camera = False; o.visible_glossy = False
    portal((-8.2, -.9, 0) if side else (-3.4, -6.15, 0), 1.55, 'orange', -90 if side else 0, 1.2)
    text(name, (-8.93, -.9, 4.95) if side else (-3.4, -6.95, 4.85), .95, 'navy', rot=(90, 0, -90 if side else 0), depth=.015, spacing=1.08); 
    if side: text(name, (1.2, -6.82, 4.18), .74, 'navy', depth=.07)
def town_club(name='SMASH TOWN'):
    """Three friendly barrels, 22 x 14 m inside."""
    for x, w, h, c, y in ((-8.0, 8.4, 5.6, 'white', -6.6), (0, 9.2, 7.6, 'orange', -8.0), (8.2, 8.4, 6.2, 'white', -6.9)): loop_unit(w, h, 14.5, (x, y, 0), c, r=2.6, thick=.5)
    portal((0, -8.0, 0), 1.7, 'white', depth=.8); text(name, (0, -8.3, 5.6), .92, 'white', depth=.08); shrubs(rounded(5, 9, 1, 60, (-8, 1)), 5.5, h=.5, dens=20, size=.16); shrubs(rounded(5, 9, 1, 60, (8.2, 1)), 6.1, h=.5, dens=20, size=.16)
def suburb_club(name='RALLY ARENA'):
    """A smooth oval with two crossing ribbons, 30 x 18 m inside."""
    L = superell(17, 10.8, 2.9, 260); wall(off(L, -.8), 0, 7.4, 'glass'); fins(off(L, -.8), 0, 7.4, 'white', 1.6, (.07, .2)); f = lambda k, p: (lambda t: k + 1.35 * math.sin(TAU * 2 * t + p))
    a, b = f(2.2, 0), f(5.0, math.pi); band(L, a, lambda t: a(t) + 1.5, 'white', out=.3, thick=.8, soft=.5); band(L, b, lambda t: b(t) + 1.7, 'blue', out=.45, thick=.9, soft=.5); band(L, 7.2, 8.0, 'white', thick=1.6); plate(off(L, .2), 7.7, 'light', .3); torus(6.4, .35, (0, 0, 8.0), 'white'); ball(6.3, (0, 0, 7.7), 'glassD', (1, 1, .22)); band(superell(13.6, 8.6, 2.7, 160), 7.7, 7.86, 'teal', thick=.5)
    portal((0, -11.2, 0), 2.0, 'orange'); text(name, (0, -11.9, 7.7), 1.25, 'blue', depth=.1); hall_inside(28, 16, 7)
def campus_club(name='LOOP COLLEGE'):
    """Shifted terraces with gardens, 30 x 18 m inside."""
    for i, (dx, dy, a, b) in enumerate(((0, 0, 17, 10.8), (-2.2, 1.0, 14.0, 9.2), (2.4, 1.8, 11.0, 7.4))):
        z = i * 4.1; L = superell(a, b, 3.0, 220, (dx, dy)); wall(off(L, -1.0), z, z + 4.1, 'glass'); fins(off(L, -1.0), z, z + 4.1, 'wood', .8, (.07, .22), keep=lambda p, t, i=i: math.sin(t * TAU * 2 + i * 1.7) > -.1); band(L, z + 3.7, z + 4.6, 'white', thick=.8, soft=.5); band(L, z + 3.52, z + 3.72, ('teal', 'orange', 'teal')[i], thick=.6); plate(off(L, .1), z + 4.2, 'light', .3)
        if i < 2: E = off(L, -.35); n = len(E); k = n // 2 + 6; shrubs(E[k:n - 8] + off(L, -1.7)[k:n - 8][::-1], z + 4.2, h=.7, dens=22, size=.18, seed=i)
    shrubs(superell(8, 5, 3, 60, (2.4, 1.8)), 12.4, h=.6, dens=14, size=.2); portal((-5, -10.6, 0), 1.9, 'teal'); text(name, (4.5, -10.4, 4.16), .62, 'navy', depth=.06)
def crown_roof(a=25., b=17., petals=5, top=13.5):
    """The palace roof: petals that rise and touch down, glass between them."""
    N, R = 640, 110; z = lambda r, t: top * (1 - .42 * r ** 2.2) - r ** 5 * (4.6 - 5.0 * abs(math.sin(petals * t / 2 + 2.356)) ** 1.2) + 1.0 * r ** 3 * math.sin(t + 2.4); v, f = [Vector((0, 0, z(0, 0)))], []; E = superell(1, 1, 2.35, N)
    P = lambda i, r: Vector((E[i % N].x * a * r, E[i % N].y * b * r, z(r, math.atan2(E[i % N].y, E[i % N].x))))
    for k in range(1, R + 1): v += [P(i, k / R) for i in range(N)]
    f = [(0, 1 + i, 1 + (i + 1) % N) for i in range(N)]
    for k in range(R - 1): f += [(1 + k * N + i, 1 + k * N + (i + 1) % N, 1 + (k + 1) * N + (i + 1) % N, 1 + (k + 1) * N + i) for i in range(N)]
    o = fix(obj('crown roof', v, f, 'shell', angle=80)); at = o.data.attributes.new('slit', 'FLOAT', 'POINT')
    for q in o.data.vertices: # > 0 = glass petal (cut sharp in the material)
        c = q.co; t = math.atan2(c.y / b, c.x / a); r = math.hypot(c.x / a, c.y / b); at.data[q.index].value = .125 * math.sin(math.pi * max(0, min(1, (r - .22) / .64))) - .002 - abs(((petals * 2 * (t + .15 * math.sin(3 * r)) / TAU + .5) % 1) - .5)
    k = M['shell'].copy(); o.data.materials[0] = k; nt = k.node_tree; bs = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'); ou = next(n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL'); an = nt.nodes.new('ShaderNodeAttribute'); an.attribute_name = 'slit'; gt = nt.nodes.new('ShaderNodeMath'); gt.operation = 'GREATER_THAN'; gt.inputs[1].default_value = 0
    g2 = nt.nodes.new('ShaderNodeBsdfPrincipled'); g2.inputs['Base Color'].default_value = (.01, .05, .10, 1); g2.inputs['Roughness'].default_value = .06; mx = nt.nodes.new('ShaderNodeMixShader'); nt.links.new(an.outputs['Fac'], gt.inputs[0]); nt.links.new(gt.outputs[0], mx.inputs[0]); nt.links.new(bs.outputs[0], mx.inputs[1]); nt.links.new(g2.outputs[0], mx.inputs[2]); nt.links.new(mx.outputs[0], ou.inputs[0])
    m = o.modifiers.new('t', 'SOLIDIFY'); m.thickness = .55; m.offset = -1
    tube([P(i, 1.0) + Vector((0, 0, -.25)) for i in range(N)], .34, 'white', closed=True); tube([P(i, 1.012) + Vector((0, 0, -.62)) for i in range(N)], .13, 'orange', closed=True); return P, N
def crown_club(name='CROWN BAY'):
    """Grand hall, 36 x 22 m inside."""
    P, N = crown_roof(); L = [Vector((*P(i, .84).xy, 0)) for i in range(N)]; g = lambda t: P(int(round(t * N)) % N, .84).z - .5; wall(L, 0, g, 'glass'); fins(L, 0, g, 'white', 1.5, (.08, .3)); band(L, 0, .5, 'white', thick=.5); hall_inside(33, 20, 9, 'teal', ((-10, -5), (-4, -5), (4, -5), (10, -5)))
    portal((0, L[N * 3 // 4].y - .1, 0), 2.9, 'orange', depth=1.8); q = tube([(-5.2, -14.6, 0), (-4.6, -14.7, 5.6), (0, -14.8, 7.0), (4.6, -14.7, 5.6), (5.2, -14.6, 0)], .01, 'white'); text(name, (0, -15.6, 7.2), 1.7, 'orange', depth=.16, spacing=1.06); tube([(-7.0, -15.55, 6.2), (7.0, -15.55, 6.2)], .12, 'white'); [tube([(x, -15.55, 0), (x, -15.55, 6.2)], .10, 'white') for x in (-6.8, 6.8)]
