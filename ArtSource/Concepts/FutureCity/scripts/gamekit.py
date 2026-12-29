"""CITY-001 phase 2: helpers for the light game models. One palette material ("City"): every face's UV sits in the middle of
one cell of an 8 x 8 picture (colour, metal/shine, glow), so any mix of plain colours is one draw call."""
import bpy, bmesh, math, os, json
from mathutils import Vector
TAU = math.tau
#        name       colour (sRGB)        smooth metal glow (times colour)
PALETTE = [
 ('white',    (.90, .905, .90),  .50, 0, 0), ('shell',   (.82, .825, .82), .35, 0, 0), ('grey',   (.60, .62, .64), .35, 0, 0), ('light',   (.72, .74, .75), .40, 0, 0),
 ('charcoal', (.19, .205, .23),  .40, 0, 0), ('beige',   (.80, .73, .62),  .25, 0, 0), ('sand',   (.70, .62, .50), .20, 0, 0), ('wood',    (.66, .46, .28), .40, 0, 0),
 ('orange',   (.93, .40, .10),   .50, 0, 0), ('blue',    (.07, .27, .70),  .50, 0, 0), ('teal',   (.10, .60, .58), .50, 0, 0), ('navy',    (.05, .10, .25), .45, 0, 0),
 ('metal',    (.68, .70, .73),   .70, .9, 0), ('dark',   (.06, .065, .075), .35, 0, 0), ('rubber', (.05, .05, .055), .15, 0, 0), ('glass',  (.07, .10, .14), .93, 0, 0),
 ('sky',      (.20, .33, .43),   .93, 0, 0), ('gold',    (.80, .62, .25),  .70, .8, 0), ('glow',  (1., .97, .90),  .30, 0, 1.6), ('glowO',  (1., .55, .16), .30, 0, 1.5),
 ('glowT',    (.25, .95, .90),   .30, 0, 1.3), ('red',   (.95, .06, .04),  .40, 0, 1.2), ('soil', (.22, .16, .11), .05, 0, 0), ('green',   (.24, .40, .16), .10, 0, 0),
 ('chrome',   (.85, .86, .88),   .88, 1, 0), ('darkwood', (.42, .28, .17), .40, 0, 0), ('mint',  (.70, .86, .83), .40, 0, 0), ('peach',   (.95, .74, .58), .35, 0, 0),
]
CELL = {p[0]: i for i, p in enumerate(PALETTE)}
def uv(cell): i = CELL[cell]; return ((i % 8 + .5) / 8, 1 - (i // 8 + .5) / 8)
def write_palette(folder):
    """T_City (colour), T_CityShine (R metal, A smoothness), T_CityGlow: 64 x 64."""
    N, S = 64, 8
    def save(name, px, data=False):
        im = bpy.data.images.new(name, N, N, alpha=True); im.colorspace_settings.name = 'Non-Color'; im.alpha_mode = 'CHANNEL_PACKED'
        buf = []
        for y in range(N):
            for x in range(N):
                i = (7 - y // S) * 8 + x // S; buf += px(PALETTE[i] if i < len(PALETTE) else ('', (1, 0, 1), 0, 0, 0))
        im.pixels = buf; im.filepath_raw = os.path.join(folder, name + '.png'); im.file_format = 'PNG'; im.save()
    save('T_City', lambda p: [*p[1], 1]); save('T_CityShine', lambda p: [p[3], p[3], p[3], p[2]]); save('T_CityGlow', lambda p: [*(c if p[4] else 0 for c in p[1]), 1])

class Model:
    def __init__(s, name): s.name = name; s.parts = {}
    def add(s, verts, faces, cell='white', mat='City', out=None):
        """out: None = closed shape, faces turned outward; a vector = faces turned towards it; False = as given."""
        verts = [Vector(v) for v in verts]
        if out is None:
            bm = bmesh.new(); bv = [bm.verts.new(v) for v in verts]; m = []
            for f in faces:
                try: m.append(bm.faces.new([bv[i] for i in f]))
                except ValueError: pass
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.verts.index_update(); faces = [[v.index for v in f.verts] for f in bm.faces]; bm.free()
        elif out is not False:
            o = Vector(out); r = []
            for f in faces:
                n = Vector((0, 0, 0)); k = len(f)
                for i in range(k): n += verts[f[i]].cross(verts[f[(i + 1) % k]])
                r.append(f if n.dot(o) >= 0 else f[::-1])
            faces = r
        P = s.parts.setdefault(mat, ([], [], [])); b = len(P[0]); P[0].extend(verts)
        for i, f in enumerate(faces): P[1].append(tuple(b + j for j in f)); P[2].append(cell[i] if isinstance(cell, list) else cell)
    # ---- shapes
    def box(s, size, at, cell='white', mat='City', bevel=0., bottom=True):
        x, y, z = [d / 2 for d in size]; c = Vector(at)
        if bevel: return s.loft([[c + Vector((px * k, py * k2, h)) for px, py, k, k2 in ((-x, -y, a, b), (x, -y, a, b), (x, y, a, b), (-x, y, a, b))] for h, a, b in ((-z, 1, 1), (z - bevel, 1, 1), (z, 1 - bevel / x, 1 - bevel / y))], cell, mat)
        v = [c + Vector((sx * x, sy * y, sz * z)) for sz in (-1, 1) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        f = [(4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)] + ([(3, 2, 1, 0)] if bottom else []); s.add(v, f, cell, mat, False)
    def loft(s, rings, cell='white', mat='City', caps=(True, True), closed=True, out=None):
        n = len(rings[0]); v = [p for r in rings for p in r]; f = []; cs = []
        for i in range(len(rings) - 1):
            for j in range(n if closed else n - 1):
                f.append((i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j)); cs.append(cell(i, j) if callable(cell) else cell)
        if caps[0]: f.append(tuple(range(n))[::-1]); cs.append(cell(-1, 0) if callable(cell) else cell)
        if caps[1]: f.append(tuple((len(rings) - 1) * n + j for j in range(n))); cs.append(cell(-2, 0) if callable(cell) else cell)
        if out is None and callable(cell): # keep the colours with their faces: turn all or none
            c = sum((Vector(p) for p in v), Vector()) / len(v); q = f[len(f) // 2 if len(rings) > 2 else 0]; k = len(q); nn = sum((Vector(v[q[i]]).cross(Vector(v[q[(i + 1) % k]])) for i in range(k)), Vector())
            m = sum((Vector(v[i]) for i in q), Vector()) / k; f = f if nn.dot(m - c) > 0 else [x[::-1] for x in f]; out = False
        s.add(v, f, cs, mat, out)
    def cyl(s, r, h, at, cell='white', mat='City', seg=12, r2=None, axis='Z', caps=(False, True)):
        c = Vector(at); r2 = r if r2 is None else r2
        def P(a, q, z): u, w = math.cos(a) * q, math.sin(a) * q; return c + (Vector((u, w, z)) if axis == 'Z' else Vector((z, u, w)) if axis == 'X' else Vector((w, z, u)))
        s.loft([[P(TAU * i / seg, q, z) for i in range(seg)] for q, z in ((r, -h / 2), (r2, h / 2))], cell, mat, caps, out=False)
    def disc(s, r, at, normal, cell, seg=12, r0=0., mat='City'):
        n = Vector(normal).normalized(); a = n.orthogonal().normalized() if abs(n.x) < .9 else Vector((0, 1, 0)); b = n.cross(a); c = Vector(at); R = lambda q: [c + (a * math.cos(TAU * i / seg) + b * math.sin(TAU * i / seg)) * q for i in range(seg)]
        if r0: s.add(R(r0) + R(r), [(i, seg + i, seg + (i + 1) % seg, (i + 1) % seg) for i in range(seg)], cell, mat, n)
        else: s.add(R(r), [tuple(range(seg))], cell, mat, n)
    def tube(s, path, r, cell='white', mat='City', seg=6, closed=False, squash=1., caps=True, flat=None):
        """Round bar along a path; r may be a function of 0..1; flat = (width, height) makes a flat bar."""
        p = [Vector(q) for q in path]; n = len(p); rings = []; up = None
        for i in range(n):
            t = (p[(i + 1) % n] - p[i - 1] if closed else p[min(n - 1, i + 1)] - p[max(0, i - 1)]).normalized()
            up = (t.orthogonal() if up is None else up - t * up.dot(t)).normalized(); w = t.cross(up); q = r(i / max(1, n - 1)) if callable(r) else r
            rings.append([p[i] + (up * math.cos(TAU * j / seg) + w * math.sin(TAU * j / seg)) * q for j in range(seg)])
        if closed: rings.append(rings[0])
        v = [x for g in rings[:n] for x in g]; f = []
        for i in range(n if closed else n - 1):
            for j in range(seg): a, b = i * seg, (i + 1) % n * seg; f.append((a + j, a + (j + 1) % seg, b + (j + 1) % seg, b + j))
        if not closed and caps: f += [tuple(range(seg))[::-1], tuple((n - 1) * seg + j for j in range(seg))]
        s.add(v, f, cell, mat)
    def frame(s, outline, depth, width, cell='white', mat='City', to=lambda x, y, z: Vector((x, y, z)), closed=True, inner=None, face=None, chamfer=0.):
        """A flat bar bent round an outline in x-z: `width` inward, `depth` (y0, y1). closed False = an arch standing on its ends."""
        n = len(outline); L = [Vector((a, 0, b)) for a, b in outline]; I = [Vector((a, 0, b)) for a, b in (inner or inset(outline, width, closed))]; y0, y1 = depth
        prof = [(L, y0, 0), (L, y1, 0), (I, y1, 0), (I, y0, 0)] if not chamfer else [(L, y0 + chamfer, 0), (L, y1 - chamfer, 0), (L, y1, chamfer), (I, y1, 0), (I, y0, 0), (L, y0, chamfer)]
        v = []
        for i in range(n):
            for (R, y, k) in prof: q = R[i] + (I[i] - L[i]).normalized() * k; v.append(to(q.x, y, q.z))
        m = len(prof); f = []
        for i in range(n if closed else n - 1):
            for j in range(m): a, b = i * m, (i + 1) % n * m; f.append((a + j, a + (j + 1) % m, b + (j + 1) % m, b + j))
        if not closed: f += [tuple(range(m)), tuple((n - 1) * m + j for j in range(m))[::-1]]
        s.add(v, f, cell, mat)
    def slab(s, outline, y0, y1, cell, mat='City', side=True, back=True):
        """A plate with an x-z outline between y0 and y1 (y0 is the front)."""
        n = len(outline); v = [(a, y, b) for y in (y0, y1) for a, b in outline]
        if not side: s.add([(a, y0, b) for a, b in outline], [tuple(range(n))], cell, mat, (0, -1, 0)); return (back and s.add([(a, y1, b) for a, b in outline], [tuple(range(n))], cell, mat, (0, 1, 0)))
        s.add(v, [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)] + [tuple(range(n))] + ([tuple(range(n, 2 * n))] if back else []), cell, mat)
    # ---- export
    def tris(s): return sum(len(f) - 2 for p in s.parts.values() for f in p[1])
    def build(s, angle=42):
        root = bpy.data.objects.new(s.name, None); bpy.context.scene.collection.objects.link(root); s.root = root
        for key, (v, f, c) in s.parts.items():
            n = f'{s.name}_{key}'; me = bpy.data.meshes.new(n); me.from_pydata([tuple(p) for p in v], [], f); me.update(); u = me.uv_layers.new(name='UVMap')
            for p in me.polygons:
                q = uv(c[p.index]) if c[p.index] in CELL else (.5, .5)
                for l in p.loop_indices: u.data[l].uv = q
            bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.triangulate(bm, faces=[g for g in bm.faces if len(g.verts) > 4]); bmesh.ops.dissolve_degenerate(bm, dist=1e-5, edges=bm.edges); bm.to_mesh(me); bm.free()
            me.shade_smooth(); me.set_sharp_from_angle(angle=math.radians(angle)); o = bpy.data.objects.new(n, me); bpy.context.scene.collection.objects.link(o); o.parent = root; me.materials.append(preview(key))
        return root
    def export(s, path, bake=False):
        bpy.ops.object.select_all(action='DESELECT')
        for o in [s.root, *s.root.children]: o.select_set(True)
        bpy.context.view_layer.objects.active = s.root
        bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'}, global_scale=1, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y',
                                 bake_space_transform=bake, use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO')
# ---- outlines (lists of (x, z))
def inset(L, d, closed=True):
    n = len(L); out = []
    A = sum(L[i][0] * L[(i + 1) % n][1] - L[(i + 1) % n][0] * L[i][1] for i in range(n)); sg = 1 if A > 0 else -1
    for i in range(n):
        a, p, b = Vector(L[i - 1] if closed or i else L[0]), Vector(L[i]), Vector(L[(i + 1) % n] if closed or i < n - 1 else L[-1])
        t0 = (p - a).normalized() if (p - a).length > 1e-6 else (b - p).normalized(); t1 = (b - p).normalized() if (b - p).length > 1e-6 else t0
        n0, n1 = Vector((-t0.y, t0.x)) * sg, Vector((-t1.y, t1.x)) * sg; m = (n0 + n1).normalized(); k = d / max(.45, m.dot(n0)); out.append((p.x + m.x * k, p.y + m.y * k))
    return out
def rrect(x0, z0, x1, z1, r, k=5):
    """Rounded rectangle, anticlockwise from the bottom right corner; r may be four radii (br, tr, tl, bl)."""
    R = r if isinstance(r, (list, tuple)) else [r] * 4; P = []
    for (cx, cz, a), q in zip(((x1, z0, -90), (x1, z1, 0), (x0, z1, 90), (x0, z0, 180)), R):
        ox, oz = cx + (-q if cx == x1 else q), cz + (-q if cz == z1 else q)
        if q < 1e-4: P.append((cx, cz)); continue
        for i in range(k): t = math.radians(a + 90 * i / (k - 1)); P.append((ox + q * math.cos(t), oz + q * math.sin(t)))
    return P
def spline(pts, k=4):
    p = [Vector(q) for q in pts]; o = []
    for i in range(len(p) - 1):
        a, b, c, d = p[max(0, i - 1)], p[i], p[i + 1], p[min(len(p) - 1, i + 2)]
        for j in range(k): t = j / k; o.append(.5 * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return o + [p[-1]]
# ---- preview materials (Blender only)
_m = {}
PLAIN = dict(CarPaint=(.85, .16, .04), Leaves=(.05, .16, .03), Bark=(.09, .05, .03), Glass=(.5, .7, .8), Barrier=(.01, .06, .35), Rubber=(.02, .02, .02), White=(.85, .85, .85), Metal=(.03, .03, .03), Wood=(.35, .17, .06))
def preview(key):
    if key in _m: return _m[key]
    m = _m[key] = bpy.data.materials.new('P_' + key); m.use_nodes = True; nt = m.node_tree; b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    if key == 'City':
        for file, sockets in (('T_City', ['Base Color']), ('T_CityGlow', ['Emission Color'])):
            t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(os.path.join(TEX, file + '.png')); t.interpolation = 'Closest'; nt.links.new(t.outputs['Color'], b.inputs[sockets[0]])
        t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(os.path.join(TEX, 'T_CityShine.png')); t.image.colorspace_settings.name = 'Non-Color'; t.image.alpha_mode = 'CHANNEL_PACKED'; t.interpolation = 'Closest'
        inv = nt.nodes.new('ShaderNodeMath'); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1; nt.links.new(t.outputs['Alpha'], inv.inputs[1]); nt.links.new(inv.outputs[0], b.inputs['Roughness']); nt.links.new(t.outputs['Color'], b.inputs['Metallic']); b.inputs['Emission Strength'].default_value = 1.5
    else: b.inputs['Base Color'].default_value = (*PLAIN.get(key, (1, 0, 1)), 1); b.inputs['Roughness'].default_value = .2 if key == 'CarPaint' else .6
    if key == 'Glass': b.inputs['Alpha'].default_value = .3
    return m
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '../../../..')); TEX = os.path.join(ROOT, 'Assets/Trainoro/Art/Textures/City'); MODELS = os.path.join(ROOT, 'Assets/Trainoro/Art/Models')
