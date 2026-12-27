"""ART-033: props of the picture scenes (own work, no text on them). Metres; every prop stands at its origin unless noted."""
import bpy, math
import scene_kit as k
from mathutils import Vector as V, Matrix as M

def obj(name, me, m, smooth=False):
    me.materials.append(m)
    for p in me.polygons: p.use_smooth = smooth
    o = bpy.data.objects.new(name, me); k.S.collection.objects.link(o); return o
def group(parts, at=(0, 0, 0), rot=(0, 0, 0), size=1):
    e = bpy.data.objects.new('Group', None); k.S.collection.objects.link(e)
    for p in parts: p.parent = e
    e.location = at; e.rotation_euler = [math.radians(a) for a in rot]; e.scale = (size,) * 3; return e
def bevel(o, w, n=3): b = o.modifiers.new('B', 'BEVEL'); b.width = w; b.segments = n; b.limit_method = 'ANGLE'; return o
def box(size, at, m, w=.004):
    x, y, z = (s / 2 for s in size); me = bpy.data.meshes.new('Box')
    me.from_pydata([(a * x, b * y, c * z) for a in (-1, 1) for b in (-1, 1) for c in (-1, 1)], [], [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)])
    o = obj('Box', me, m); o.location = at; return bevel(o, w)
def slab(pts, depth, m, w=.01):
    """A flat outline in the picture plane (x, z), front towards the camera."""
    n = len(pts); me = bpy.data.meshes.new('Slab'); me.from_pydata([(x, -depth / 2, z) for x, z in pts] + [(x, depth / 2, z) for x, z in pts], [], [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))] + [(i, i + n, (i + 1) % n + n, (i + 1) % n) for i in range(n)])
    me.validate(); o = obj('Slab', me, m)
    import bmesh; b = bmesh.new(); b.from_mesh(me); bmesh.ops.recalc_face_normals(b, faces=b.faces); b.to_mesh(me); b.free(); return bevel(o, w, 4)
def torus(R, r, at, rot, m):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, major_segments=64, minor_segments=20, location=at, rotation=[math.radians(a) for a in rot]); bpy.ops.object.shade_smooth(); o = bpy.context.object; o.data.materials.append(m); return o
def ball(r, at, m, sc=(1, 1, 1)):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=r, segments=40, ring_count=20, location=at); bpy.ops.object.shade_smooth(); o = bpy.context.object; o.scale = sc; o.data.materials.append(m); return o
def rod(r, a, b, m):
    a, b = V(a), V(b); o = k.lathe('Rod', [(0, 0), (r, 0), (r, (b - a).length), (0, (b - a).length)], m, 24); o.location = a; o.rotation_euler = (b - a).to_track_quat('Z', 'Y').to_euler(); return o

def gold(): return k.mat('Gold', (1, .60, .10), .24, .3, 0, .9)
def trophy():
    g = gold(); dark = k.mat('Base', (.05, .07, .16), .3, .5)
    cup = k.lathe('Cup', [(0, .10), (.055, .10), (.050, .115), (.016, .135), (.013, .165), (.026, .18), (.013, .195), (.02, .21), (.07, .235), (.105, .285), (.122, .35), (.128, .41), (.136, .416), (.134, .424), (.122, .42), (.114, .35), (.09, .28), (0, .25)], g)
    base = k.lathe('Foot', [(0, 0), (.082, 0), (.086, .006), (.086, .03), (.07, .04), (.066, .09), (.06, .10), (0, .10)], dark); ring = k.lathe('Ring', [(.0668, .058), (.0725, .058), (.0715, .082), (.0655, .082)], g)
    ears = [torus(.055, .009, (s * .135, 0, .335), (90, 0, 0), g) for s in (-1, 1)]
    star = slab([((.04 if i % 2 == 0 else .017) * math.sin(math.pi * i / 5), (.04 if i % 2 == 0 else .017) * math.cos(math.pi * i / 5) + .35) for i in range(10)], .012, k.mat('Star', (1, .85, .45), .2, .4, .25, .4), .002); star.location = (0, -.124, 0)
    return [cup, base, ring, star] + ears
def key():
    g = gold(); return [torus(.085, .02, (0, 0, .36), (90, 0, 0), g), k.lathe('Shaft', [(0, -.02), (.018, -.02), (.02, 0), (.02, .27), (.034, .275), (.034, .29), (.02, .295), (0, .295)], g), box((.075, .022, .032), (.05, 0, .02), g, .005), box((.055, .022, .03), (.04, 0, .075), g, .005)]
def arrow(m, up=True):
    s = 1 if up else -1; return slab([(-.16, -.5 * s), (.16, -.5 * s), (.16, .05 * s), (.36, .05 * s), (0, .52 * s), (-.36, .05 * s), (-.16, .05 * s)], .10, m, .025)
def star(r, m): return slab([((r if i % 2 == 0 else r * .5) * math.sin(math.pi * i / 5), (r if i % 2 == 0 else r * .5) * math.cos(math.pi * i / 5)) for i in range(10)], .10, m, .03)
def carton(w, d, h, at, turn=0, opened=False):
    c = k.mat('Carton', (.55, .32, .14), .8); t = k.mat('Tape', (1, .45, .06), .35, .3); f = k.mat('Mark', (.06, .22, .62), .6)
    L = [box((w, d, h), (0, 0, h / 2), c, .006), box((w * .16, d + .003, h * .30), (0, 0, h * .855), t, .001), box((w * .16, d + .002, .003), (0, 0, h + .001), t, .0005)]
    m = bat_mark(min(w, h) * .26, f); m.location = (-w * .26, -d / 2 - .002, h * .36); L.append(m)
    return group(L, at, (0, 0, turn))
def bat_mark(r, m):
    """The outline of a bat and a ball, printed on the cartons."""
    pts = [(r * .8 * math.sin(a), r * .8 * math.cos(a)) for a in [math.radians(x) for x in range(-155, 156, 10)]]; pts += [(r * .16, -r * .85), (r * .16, -r * 1.5), (-r * .16, -r * 1.5), (-r * .16, -r * .85)]
    a = slab(pts, .002, m, .0004); a.rotation_euler = (0, math.radians(35), 0); b = slab([(r * .22 * math.cos(x * math.pi / 12) + r * 1.15, r * .22 * math.sin(x * math.pi / 12) - r * .2) for x in range(24)], .002, m, .0004); b.parent = a; return a
def coin(at, rot=(0, 0, 0)): o = k.lathe('Coin', [(0, .001), (.025, .001), (.026, 0), (.030, 0), (.0315, .002), (.0315, .006), (.030, .008), (.026, .008), (.025, .007), (0, .007)], gold(), 64); o.location = at; o.rotation_euler = [math.radians(a) for a in rot]; return o
def bucket():
    m = k.mat('Bucket', (.95, .30, .03), .3, .5); s = k.mat('Steel', (.75, .78, .82), .25, 0, 0, .9); w = k.mat('Water', (.25, .62, .95), .06, 1)
    return [k.lathe('Bucket', [(0, 0), (.095, 0), (.10, .005), (.135, .24), (.143, .243), (.143, .253), (.13, .253), (.128, .24), (.095, .01), (0, .01)], m), k.lathe('Water', [(0, .205), (.126, .205)], w), torus(.142, .0035, (0, 0, .245), (14, 0, 0), s)]
def drop(at, r, m=None):
    m = m or k.mat('Drop', (.22, .58, 1), .08, 1, .12); o = k.lathe('Drop', [(0, -r)] + [(r * math.sin(a), -r * math.cos(a)) for a in [math.radians(x) for x in range(10, 111, 10)]] + [(r * .55, r * 1.05), (r * .2, r * 1.8), (0, r * 2.3)], m, 40); o.location = at; return o
def cake(n=9):
    a = k.mat('Icing', (1, .93, .84), .35, .4); b = k.mat('Sponge', (.10, .30, .80), .4, .4); o = k.mat('Rim', (1, .42, .06), .35, .5); w = k.mat('Plate', (.85, .87, .92), .2, .6); fl = k.mat('Flame', (1, .36, .03), .5, 0, 2.2)
    L = [k.lathe('Plate', [(0, 0), (.13, 0), (.20, .014), (.197, .02), (.12, .008), (0, .008)], w), k.lathe('Tier1', [(0, .008), (.155, .008), (.16, .015), (.16, .10), (.152, .11), (0, .11)], b), k.lathe('Tier2', [(0, .11), (.105, .11), (.11, .117), (.11, .18), (.102, .19), (0, .19)], a)]
    L += [ball(.013, (.158 * math.cos(x), .158 * math.sin(x), .108), a) for x in [2 * math.pi * i / 26 for i in range(26)]] + [ball(.010, (.108 * math.cos(x), .108 * math.sin(x), .117), o) for x in [2 * math.pi * i / 22 for i in range(22)]]
    for i in range(n):
        x, y = (.075 * math.cos(2 * math.pi * i / n + .3), .075 * math.sin(2 * math.pi * i / n + .3)); L += [rod(.0045, (x, y, .19), (x, y, .255), o if i % 2 else b), drop((x, y, .27), .0075, fl)]
    return L
def camera():
    """A television camera looking towards +Y (we see it from behind and aside)."""
    d = k.mat('Cam', (.035, .04, .055), .35, .3); g = k.mat('CamG', (.12, .13, .16), .5); o = k.mat('CamO', (1, .42, .06), .4, .4); r = k.mat('Rec', (1, .02, .01), .4, 0, 1.5); s = k.mat('Screen', (.12, .42, .95), .2, .5, .35)
    lens = k.lathe('Lens', [(0, 0), (.05, 0), (.05, .10), (.064, .11), (.064, .19), (.055, .19), (.05, .17), (0, .165)], g); lens.rotation_euler = (math.radians(-90), 0, 0); lens.location = (0, .17, 0)
    return [box((.15, .34, .19), (0, 0, 0), d, .015), box((.152, .10, .02), (0, .04, .05), o, .003), lens, box((.03, .22, .03), (0, .02, .15), d, .008), box((.03, .03, .06), (0, -.07, .115), d, .005), box((.03, .03, .06), (0, .11, .115), d, .005),
            box((.17, .012, .11), (-.17, -.12, .06), d, .006), box((.15, .004, .092), (-.17, -.128, .06), s, .001), ball(.011, (.045, -.172, .06), r), rod(.018, (0, 0, -.09), (0, 0, -.9), g)]
def mic(foam, a, b):
    """A microphone from the hand end a to the head b."""
    a, b = V(a), V(b); d = (b - a).normalized(); f = k.mat('Foam', foam, .95); h = k.mat('MicH', (.04, .045, .06), .35, .3); r = k.mat('MicR', (.9, .92, .96), .4); L = [rod(.014, a, b, h), ball(.036, b + d * .02, f, (1, 1, 1)), rod(.024, b - d * .055, b - d * .02, r)]; return L
