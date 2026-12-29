"""CITY-001 concept kit: shapes, materials, buildings, cars, trees, street objects. Metres, Z up. Used by the picture scripts."""
import bpy, bmesh, math, os, random
from mathutils import Matrix, Vector, noise
HERE = os.path.dirname(os.path.abspath(__file__)); BASE = os.path.join(HERE, '..'); ROOT = os.path.join(HERE, '../../../..')
TAU = math.tau; M = {}; rnd = random.Random(7)

# ------------------------------------------------------------------ scene
def start():
    bpy.ops.wm.read_factory_settings(use_empty=True); M.clear(); sc = bpy.context.scene
    materials(); return sc
def bg(w, t): return next(n for n in w.node_tree.nodes if n.type == t)
def sky(elev=38, rot=140, sun=1.0, strength=.17, clouds=True, exposure=0.0):
    sc = bpy.context.scene; w = bpy.data.worlds.new('Sky'); sc.world = w; w.use_nodes = True; nt = w.node_tree; b = bg(w, 'BACKGROUND')
    t = nt.nodes.new('ShaderNodeTexSky'); ids = [i.identifier for i in t.bl_rna.properties['sky_type'].enum_items]
    t.sky_type = next(i for i in ('MULTIPLE_SCATTERING', 'NISHITA', 'HOSEK_WILKIE') if i in ids)
    for k, v in (('sun_disc', False), ('sun_elevation', math.radians(elev)), ('sun_rotation', math.radians(rot)), ('altitude', 200), ('air_density', 1), ('ozone_density', 2.2)):
        if hasattr(t, k): setattr(t, k, v)
    out = t.outputs[0]
    if clouds: # soft fair-weather clouds painted on the sky dome
        tc = nt.nodes.new('ShaderNodeTexCoord'); sep = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(tc.outputs['Generated'], sep.inputs[0])
        comb = nt.nodes.new('ShaderNodeCombineXYZ')
        add = nt.nodes.new('ShaderNodeMath'); add.operation = 'ADD'; add.inputs[1].default_value = .13; nt.links.new(sep.outputs[2], add.inputs[0])
        for i in (0, 1):
            d = nt.nodes.new('ShaderNodeMath'); d.operation = 'DIVIDE'; nt.links.new(sep.outputs[i], d.inputs[0]); nt.links.new(add.outputs[0], d.inputs[1]); nt.links.new(d.outputs[0], comb.inputs[i])
        n = nt.nodes.new('ShaderNodeTexNoise'); n.inputs['Scale'].default_value = 1.15; n.inputs['Detail'].default_value = 9; n.inputs['Roughness'].default_value = .56; nt.links.new(comb.outputs[0], n.inputs['Vector'])
        r = nt.nodes.new('ShaderNodeMapRange'); r.inputs[1].default_value = .52; r.inputs[2].default_value = .74; nt.links.new(n.outputs[0], r.inputs[0])
        h = nt.nodes.new('ShaderNodeMapRange'); h.inputs[1].default_value = .0; h.inputs[2].default_value = .16; nt.links.new(sep.outputs[2], h.inputs[0])
        k = nt.nodes.new('ShaderNodeMath'); k.operation = 'MULTIPLY'; nt.links.new(r.outputs[0], k.inputs[0]); nt.links.new(h.outputs[0], k.inputs[1])
        mix = nt.nodes.new('ShaderNodeMix'); mix.data_type = 'RGBA'; nt.links.new(k.outputs[0], mix.inputs[0]); nt.links.new(out, mix.inputs[6]); mix.inputs[7].default_value = (3.4, 3.5, 3.7, 1); out = mix.outputs[2]
    nt.links.new(out, b.inputs[0]); b.inputs[1].default_value = strength
    l = bpy.data.lights.new('Sun', 'SUN'); l.energy = 3.1 * sun; l.angle = math.radians(1.2); l.color = (1, .945, .86)
    o = bpy.data.objects.new('Sun', l); sc.collection.objects.link(o); a = math.radians(rot)
    d = Vector((math.sin(a) * math.cos(math.radians(elev)), math.cos(a) * math.cos(math.radians(elev)), math.sin(math.radians(elev))))
    o.rotation_euler = d.to_track_quat('Z', 'Y').to_euler(); sc.view_settings.exposure = exposure; return o
def camera(at, to, lens=35, shift=(0, 0), fstop=None):
    sc = bpy.context.scene; c = bpy.data.cameras.new('Cam'); o = bpy.data.objects.new('Cam', c); sc.collection.objects.link(o); sc.camera = o
    o.location = at; o.rotation_euler = (Vector(to) - Vector(at)).to_track_quat('-Z', 'Y').to_euler(); c.lens = lens; c.shift_x, c.shift_y = shift; c.clip_end = 2000
    if fstop: c.dof.use_dof = True; c.dof.focus_distance = (Vector(to) - Vector(at)).length; c.dof.aperture_fstop = fstop
    return o
LABELS = []
def label(name, sub, at): LABELS.append((name, sub, Vector(at)))
def save_labels(path):
    from bpy_extras.object_utils import world_to_camera_view as w; import json; sc = bpy.context.scene; bpy.context.view_layer.update()
    json.dump([(n, s, *w(sc, sc.camera, p)[:2]) for n, s, p in LABELS], open(path, 'w'))
def render(name, final=False, size=(1920, 1080), samples=None, look='AgX - High Contrast'):
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; p = bpy.context.preferences.addons['cycles'].preferences
    for t in ('OPTIX', 'CUDA'):
        try: p.compute_device_type = t; p.get_devices(); break
        except TypeError: pass
    for d in p.devices: d.use = d.type != 'CPU'
    c = sc.cycles; c.device = 'GPU'; c.samples = samples or (160 if final else 48); c.use_adaptive_sampling = True; c.adaptive_threshold = .025 if final else .06; c.use_denoising = True
    c.max_bounces = 10; c.transparent_max_bounces = 24; c.sample_clamp_indirect = 6; c.caustics_reflective = c.caustics_refractive = False
    sc.view_settings.view_transform = 'AgX'
    try: sc.view_settings.look = look
    except TypeError: pass
    sc.render.resolution_x, sc.render.resolution_y = size; sc.render.resolution_percentage = 100 if final else 50
    sc.render.image_settings.file_format = 'PNG'; sc.render.filepath = os.path.join(BASE, 'renders' if final else 'work', name + '.png'); LABELS and save_labels(os.path.join(BASE, 'work', name + '.json')); bpy.ops.render.render(write_still=True)

# ------------------------------------------------------------------ materials
def mat(name, col, rough=.45, metal=0., emit=0., coat=0., bump=None, vary=0.):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'); M[name] = m
    b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Roughness'].default_value = rough; b.inputs['Metallic'].default_value = metal
    if coat: b.inputs['Coat Weight'].default_value = coat; b.inputs['Coat Roughness'].default_value = .04
    if emit: b.inputs['Emission Color'].default_value = (*col, 1); b.inputs['Emission Strength'].default_value = emit
    if vary or bump:
        tc = nt.nodes.new('ShaderNodeNewGeometry'); n = nt.nodes.new('ShaderNodeTexNoise'); n.inputs['Scale'].default_value = (bump or (3, 0))[0]; n.inputs['Detail'].default_value = 6; nt.links.new(tc.outputs['Position'], n.inputs['Vector'])
        if vary:
            r = nt.nodes.new('ShaderNodeMapRange'); r.inputs[3].default_value = 1 - vary; r.inputs[4].default_value = 1 + vary; nt.links.new(n.outputs[0], r.inputs[0])
            v = nt.nodes.new('ShaderNodeVectorMath'); v.operation = 'SCALE'; v.inputs[0].default_value = col; nt.links.new(r.outputs[0], v.inputs[3]); nt.links.new(v.outputs[0], b.inputs['Base Color'])
        if bump: q = nt.nodes.new('ShaderNodeBump'); q.inputs['Strength'].default_value = bump[1]; q.inputs['Distance'].default_value = .02; nt.links.new(n.outputs[0], q.inputs['Height']); nt.links.new(q.outputs[0], b.inputs['Normal'])
    return m
def glass(name, tint, through=.55, rough=.02, spec=1.0):
    """Thin window glass: tinted see-through plus a mirror that grows at flat angles."""
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); M[name] = m; N = nt.nodes.new; L = nt.links.new
    out = N('ShaderNodeOutputMaterial'); t = N('ShaderNodeBsdfTransparent'); t.inputs[0].default_value = (*[c * through for c in tint], 1); g = N('ShaderNodeBsdfGlossy'); g.inputs['Roughness'].default_value = rough; g.inputs[0].default_value = (.92, .97, 1, 1)
    f = N('ShaderNodeLayerWeight'); f.inputs[0].default_value = .34; r = N('ShaderNodeMapRange'); r.inputs[3].default_value = .16 * spec; r.inputs[4].default_value = .95; L(f.outputs['Fresnel'], r.inputs[0])
    x = N('ShaderNodeMixShader'); L(r.outputs[0], x.inputs[0]); L(t.outputs[0], x.inputs[1]); L(g.outputs[0], x.inputs[2]); L(x.outputs[0], out.inputs[0]); return m
def tiles(name, a, b, sx, sy, line=.012, rough=.6, linecol=None, offset=.5):
    """Large-format paving / panels in world XY."""
    m = mat(name, a, rough); nt = m.node_tree; bs = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'); N = nt.nodes.new
    p = N('ShaderNodeNewGeometry'); t = N('ShaderNodeTexBrick'); nt.links.new(p.outputs['Position'], t.inputs['Vector']); t.offset = offset
    t.inputs['Color1'].default_value = (*a, 1); t.inputs['Color2'].default_value = (*b, 1); t.inputs['Mortar'].default_value = (*(linecol or [c * .6 for c in a]), 1)
    t.inputs['Scale'].default_value = 1; t.inputs['Mortar Size'].default_value = line; t.inputs['Brick Width'].default_value = sx; t.inputs['Row Height'].default_value = sy
    nt.links.new(t.outputs['Color'], bs.inputs['Base Color']); return m
ORANGE, BLUE, TEAL = (.95, .19, .005), (.006, .055, .42), (.004, .33, .33)
def materials():
    mat('white', (.82, .82, .80), .32, coat=.25); mat('shell', (.88, .87, .84), .38); mat('grey', (.42, .44, .46), .45); mat('light', (.62, .63, .63), .5); mat('charcoal', (.035, .04, .05), .42); mat('beige', (.62, .50, .36), .6); mat('sand', (.74, .65, .52), .65)
    mat('orange', ORANGE, .33, coat=.4); mat('blue', BLUE, .33, coat=.4); mat('teal', TEAL, .35, coat=.4); mat('navy', (.012, .03, .11), .4)
    mat('metal', (.72, .74, .77), .22, 1); mat('dark', (.02, .022, .026), .3, .6); mat('rubber', (.015, .015, .017), .75); mat('gold', (.85, .55, .2), .25, 1)
    mat('wood', (.50, .27, .115), .5, vary=.18, bump=(6, .1)); mat('concrete', (.52, .51, .49), .75, vary=.08, bump=(4, .15)); mat('asphalt', (.055, .058, .064), .82, vary=.15, bump=(60, .5))
    mat('grass', (.085, .19, .035), .9, vary=.35, bump=(9, .8)); mat('soil', (.06, .04, .028), .95); mat('trunk', (.13, .085, .055), .85, bump=(14, .8)); mat('line', (.85, .86, .86), .55)
    for i, c in enumerate(((.095, .235, .035), (.14, .30, .05), (.06, .17, .04), (.20, .32, .06), (.55, .16, .03))): leaf('leaf%d' % i, c)
    mat('glow', (1, .93, .80), emit=5); mat('glowO', (1, .34, .04), emit=4.5); mat('glowB', (.15, .5, 1), emit=4); mat('glowT', (.1, .95, .85), emit=3); mat('red', (1, .03, .02), emit=5); mat('warm', (1, .80, .55), emit=1.6)
    glass('glass', (.62, .84, .92)); glass('glassD', (.25, .38, .46), .5); glass('clear', (.9, .97, 1), .9, spec=.6); glass('carglass', (.05, .07, .09), .55, spec=.9); glass('water', (.12, .45, .50), .6, .06)
    tiles('paving', (.60, .585, .555), (.53, .52, .50), 1.5, .75); tiles('pavingD', (.24, .25, .265), (.20, .21, .225), 1.5, .75)
    mat('fabricO', (.85, .22, .03), .9, bump=(180, .3)); mat('fabricB', (.03, .13, .42), .9, bump=(180, .3)); mat('fabricG', (.46, .46, .46), .92, bump=(180, .3)); mat('fabricW', (.78, .74, .67), .92, bump=(180, .3)); mat('fabricT', (.03, .42, .42), .9, bump=(180, .3))
def leaf(name, c):
    m = mat(name, c, .55); nt = m.node_tree; b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'); o = next(n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL')
    t = nt.nodes.new('ShaderNodeBsdfTranslucent'); t.inputs[0].default_value = (*[min(1, x * 1.9) for x in c], 1); x = nt.nodes.new('ShaderNodeMixShader'); x.inputs[0].default_value = .35
    nt.links.new(b.outputs[0], x.inputs[1]); nt.links.new(t.outputs[0], x.inputs[2]); nt.links.new(x.outputs[0], o.inputs[0]); return m

# ------------------------------------------------------------------ shapes
def obj(name, verts, faces, mt, smooth=True, angle=40, parent=None):
    me = bpy.data.meshes.new(name); me.from_pydata([tuple(v) for v in verts], [], faces); me.validate(); me.materials.append(M[mt] if isinstance(mt, str) else mt)
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    if smooth: me.shade_smooth(); me.set_sharp_from_angle(angle=math.radians(angle))
    if parent: o.parent = parent
    return o
def fix(o):
    b = bmesh.new(); b.from_mesh(o.data); bmesh.ops.recalc_face_normals(b, faces=b.faces); b.to_mesh(o.data); b.free(); return o
def group(name, at=(0, 0, 0), rot=0., objs=(), scale=1):
    e = bpy.data.objects.new(name, None); bpy.context.scene.collection.objects.link(e)
    for o in objs:
        if o is not None and o.parent is None: o.parent = e
    e.location = at; e.rotation_euler.z = math.radians(rot); e.scale = (scale,) * 3; return e
class grab:
    """with grab('Car', at, rot) as g: everything made inside belongs to one movable group."""
    def __init__(s, name, at=(0, 0, 0), rot=0., scale=1): s.a = (name, at, rot, scale)
    def __enter__(s): s.old = set(bpy.context.scene.collection.all_objects); return s
    def __exit__(s, *x): n, at, rot, sc = s.a; s.e = group(n, at, rot, [o for o in bpy.context.scene.collection.all_objects if o not in s.old and o.parent is None], sc)
def copy(e, at, rot=0., scale=None, swap=None):
    """Linked copy of a group."""
    def dup(o, p):
        q = o.copy(); bpy.context.scene.collection.objects.link(q); q.parent = p
        if swap and q.type == 'MESH':
            for i, s in enumerate(q.material_slots):
                if s.material and s.material.name in swap: s.link = 'OBJECT'; s.material = M[swap[s.material.name]]
        for c in o.children: dup(c, q)
        return q
    q = dup(e, None); q.location = at; q.rotation_euler.z = math.radians(rot)
    if scale: q.scale = (scale,) * 3
    return q
def box(size, at, mt, bevel=.03, rot=0., seg=3, tilt=None):
    x, y, z = [s / 2 for s in size]; b = bmesh.new(); bmesh.ops.create_cube(b, size=1)
    for v in b.verts: v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
    bevel = min(bevel, min(size) * .49)
    if bevel > 0: bmesh.ops.bevel(b, geom=b.edges[:], offset=bevel, segments=seg, profile=.5, affect='EDGES')
    me = bpy.data.meshes.new('box'); b.to_mesh(me); b.free(); me.materials.append(M[mt]); o = bpy.data.objects.new('box', me); bpy.context.scene.collection.objects.link(o)
    me.shade_smooth(); me.set_sharp_from_angle(angle=math.radians(50)); o.location = at; o.rotation_euler = (*(tilt or (0, 0)), math.radians(rot)); return o
def cyl(r, h, at, mt, r2=None, seg=48, axis='Z', bevel=0.):
    b = bmesh.new(); bmesh.ops.create_cone(b, cap_ends=True, segments=seg, radius1=r, radius2=r if r2 is None else r2, depth=h)
    if bevel: bmesh.ops.bevel(b, geom=[e for e in b.edges if abs(e.verts[0].co.z - e.verts[1].co.z) < 1e-5], offset=bevel, segments=3, profile=.5, affect='EDGES')
    me = bpy.data.meshes.new('cyl'); b.to_mesh(me); b.free(); me.materials.append(M[mt]); me.shade_smooth(); me.set_sharp_from_angle(angle=math.radians(50))
    o = bpy.data.objects.new('cyl', me); bpy.context.scene.collection.objects.link(o); o.location = at
    if axis == 'X': o.rotation_euler.y = math.pi / 2
    if axis == 'Y': o.rotation_euler.x = math.pi / 2
    return o
def ball(r, at, mt, scale=(1, 1, 1), seg=40):
    b = bmesh.new(); bmesh.ops.create_uvsphere(b, u_segments=seg, v_segments=seg // 2, radius=r); me = bpy.data.meshes.new('ball'); b.to_mesh(me); b.free(); me.materials.append(M[mt]); me.shade_smooth()
    o = bpy.data.objects.new('ball', me); bpy.context.scene.collection.objects.link(o); o.location = at; o.scale = scale; return o
def torus(R, r, at, mt, axis='Z', seg=72, squash=1.):
    v, f, k = [], [], 14
    for i in range(seg):
        a = TAU * i / seg
        for j in range(k): c = TAU * j / k; v.append(((R + r * math.cos(c)) * math.cos(a), (R + r * math.cos(c)) * math.sin(a), r * squash * math.sin(c)))
    for i in range(seg):
        for j in range(k): f.append((i * k + j, (i + 1) % seg * k + j, (i + 1) % seg * k + (j + 1) % k, i * k + (j + 1) % k))
    o = obj('torus', v, f, mt); o.location = at
    if axis == 'X': o.rotation_euler.y = math.pi / 2
    if axis == 'Y': o.rotation_euler.x = math.pi / 2
    return o
def tube(path, r, mt, closed=False, seg=12, rfn=None):
    """A round bar along points."""
    P = [Vector(p) for p in path]; n = len(P); v, f = [], []; up = Vector((0, 0, 1)); last = None
    for i, p in enumerate(P):
        d = (P[(i + 1) % n] - P[i - 1]) if closed or 0 < i < n - 1 else (P[1] - P[0] if i == 0 else P[-1] - P[-2]); d.normalize()
        s = last if last is not None else (Vector((1, 0, 0)) if abs(d.z) > .9 else up); s = (s - d * s.dot(d)).normalized(); last = s; t = d.cross(s); q = r * (rfn(i / max(1, n - 1)) if rfn else 1)
        for j in range(seg): a = TAU * j / seg; v.append(p + s * math.cos(a) * q + t * math.sin(a) * q)
    m = n if closed else n - 1
    for i in range(m):
        for j in range(seg): f.append((i * seg + j, i * seg + (j + 1) % seg, (i + 1) % n * seg + (j + 1) % seg, (i + 1) % n * seg + j))
    if not closed: f.append(tuple(range(seg))[::-1]); f.append(tuple((n - 1) * seg + j for j in range(seg)))
    return fix(obj('tube', v, f, mt))
def spow(x, e): return math.copysign(abs(x) ** e, x)
def superell(a, b, n=3.2, N=160, at=(0, 0), start=0.):
    e = 2 / n; return [Vector((at[0] + a * spow(math.cos(TAU * i / N + start), e), at[1] + b * spow(math.sin(TAU * i / N + start), e), 0)) for i in range(N)]
def even(pts, N, closed=True):
    """Same curve, evenly spaced points."""
    P = pts + [pts[0]] if closed else pts; d = [0]
    for a, b in zip(P, P[1:]): d.append(d[-1] + (b - a).length)
    out, j = [], 0
    for i in range(N):
        s = d[-1] * i / (N if closed else N - 1)
        while j < len(d) - 2 and d[j + 1] < s: j += 1
        k = (s - d[j]) / max(1e-9, d[j + 1] - d[j]); out.append(P[j].lerp(P[j + 1], k))
    return out
def rounded(w, d, r, N=160, at=(0, 0)):
    """Rounded rectangle; r one number or four (from +x+y anticlockwise)."""
    rs = r if isinstance(r, (list, tuple)) else [r] * 4; p = []
    for i, (sx, sy) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
        q = rs[i]
        for k in range(25): a = math.pi / 2 * (i + k / 24); p.append(Vector((at[0] + sx * (w / 2 - q) + q * math.cos(a), at[1] + sy * (d / 2 - q) + q * math.sin(a), 0)))
    return even([x for i, x in enumerate(p) if i == 0 or (x - p[i - 1]).length > 1e-6], N)
def smooth_loop(ctrl, N=200):
    """Closed Catmull-Rom curve through points."""
    c = [Vector((*p, 0)) for p in ctrl]; n = len(c); p = []
    for i in range(n):
        a, b, d, e = c[i - 1], c[i], c[(i + 1) % n], c[(i + 2) % n]
        for k in range(24): t = k / 24; p.append(.5 * ((2 * b) + (d - a) * t + (2 * a - 5 * b + 4 * d - e) * t * t + (3 * b - a - 3 * d + e) * t ** 3))
    return even(p, N)
def normals(L):
    n = len(L); area = sum(L[i].x * L[(i + 1) % n].y - L[(i + 1) % n].x * L[i].y for i in range(n)); s = 1 if area > 0 else -1; out = []
    for i in range(n): d = (L[(i + 1) % n] - L[i - 1]).normalized(); out.append(Vector((d.y, -d.x, 0)) * s)
    return out
def off(L, d): return [p + n * (d(i / len(L)) if callable(d) else d) for i, (p, n) in enumerate(zip(L, normals(L)))]
def F(x): return x if callable(x) else (lambda t: x)
def band(L, z0, z1, mt, out=0., thick=.5, soft=.38, k=18, name='band'):
    """A ribbon round a plan curve: z0(t)..z1(t), pushed out(t), rounded cross-section."""
    N = normals(L); z0, z1, out = F(z0), F(z1), F(out); v, f, n = [], [], len(L)
    for i, p in enumerate(L):
        t = i / n; a, b, o = z0(t), z1(t), out(t); h = max(.02, (b - a) / 2); e = min(1, soft)
        for j in range(k): c = TAU * j / k; v.append(p + N[i] * (o + thick / 2 * spow(math.cos(c), e)) + Vector((0, 0, (a + b) / 2 + h * spow(math.sin(c), e * min(1, thick / 2 / h + .25)))))
    for i in range(n):
        for j in range(k): f.append((i * k + j, (i + 1) % n * k + j, (i + 1) % n * k + (j + 1) % k, i * k + (j + 1) % k))
    return fix(obj(name, v, f, mt, angle=60))
def wall(L, z0, z1, mt, out=0., cols=1, lean=0., name='wall'):
    z0, z1 = F(z0), F(z1); A, B = off(L, out), off(L, (lambda t: F(out)(t) + F(lean)(t))); n = len(L); v = [p + Vector((0, 0, z0(i / n))) for i, p in enumerate(A)] + [p + Vector((0, 0, z1(i / n))) for i, p in enumerate(B)]
    return obj(name, v, [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)], mt, angle=70)
def plate(L, z, mt, h=.3, name='plate', out=0.):
    """Flat slab with a plan curve."""
    A = off(L, out); n = len(A); v = [p + Vector((0, 0, z)) for p in A] + [p + Vector((0, 0, z - h)) for p in A]
    return fix(obj(name, v, [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))] + [(i, n + i, n + (i + 1) % n, (i + 1) % n) for i in range(n)], mt, angle=35))
def fins(L, z0, z1, mt, every=1.5, size=(.07, .16), out=0., keep=None, lean=0.):
    """Upright bars along a plan curve (mullions, louvres)."""
    n0 = max(3, int(sum((L[(i + 1) % len(L)] - L[i]).length for i in range(len(L))) / every)); P = even(off(L, out), n0); Q = normals(P); z0, z1 = F(z0), F(z1); v, f = [], []
    for i, (p, q) in enumerate(zip(P, Q)):
        t = i / n0
        if keep and not keep(p, t): continue
        s = Vector((-q.y, q.x, 0)); b = len(v)
        for z, o in ((z0(t), 0), (z1(t), F(lean)(t))):
            for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1)): v.append(p + s * x * size[0] / 2 + q * (o + y * size[1] / 2) + Vector((0, 0, z)))
        f += [(b, b + 1, b + 2, b + 3), (b + 4, b + 7, b + 6, b + 5)] + [(b + a, b + 4 + a, b + 4 + (a + 1) % 4, b + (a + 1) % 4) for a in range(4)]
    return fix(obj('fins', v, f, mt, smooth=False)) if v else None
def text(s, at, size, mt, rot=(90, 0, 0), depth=.06, align='CENTER', font='Bold', bevel=.006, spacing=1.):
    c = bpy.data.curves.new('text', 'FONT'); c.body = s; c.size = size; c.extrude = depth; c.bevel_depth = bevel; c.align_x = align; c.align_y = 'CENTER'; c.space_character = spacing
    p = os.path.join(BASE, 'work/font.ttf'); c.font = bpy.data.fonts.load(p, check_existing=True) if os.path.exists(p) else c.font
    o = bpy.data.objects.new('text', c); bpy.context.scene.collection.objects.link(o); c.materials.append(M[mt]); o.location = at; o.rotation_euler = [math.radians(a) for a in rot]; return o
def ground(size, mt, z=0., at=(0, 0)): return obj('ground', [(at[0] - size[0] / 2, at[1] - size[1] / 2, z), (at[0] + size[0] / 2, at[1] - size[1] / 2, z), (at[0] + size[0] / 2, at[1] + size[1] / 2, z), (at[0] - size[0] / 2, at[1] + size[1] / 2, z)], [(0, 1, 2, 3)], mt, smooth=False)

# ------------------------------------------------------------------ people and tables from the game (read only)
_p = {}
def person(who, pose, at, rot=0., kit=None):
    """who: A..E, pose: stand walk sit play. rot 0 = looks along -Y."""
    if not _p:
        with bpy.data.libraries.load(os.path.join(BASE, 'work/people.blend'), link=False) as (a, b): b.objects = [n for n in a.objects if n.startswith('P_')]
        _p.update({o.name: o for o in b.objects})
    n = next(k for k in _p if k.startswith(f'P_{who}_{"Sport" if kit else "Street"}') and k.endswith(pose)); o = _p[n].copy(); bpy.context.scene.collection.objects.link(o)
    o.location = at; o.rotation_euler = (0, 0, math.radians(rot)); o.color = (*{'o': (1, .33, .03), 'b': (.05, .22, .8), 't': (.03, .6, .58), 'w': (.95, .95, .95)}[kit or 'w'], 1); return o
def reset(): _p.clear()
def table(at, rot=0., kind='Table_Competition', top=(.02, .10, .36)):
    with bpy.data.libraries.load(os.path.join(ROOT, 'ArtSource/Equipment/Tables.blend'), link=False) as (a, b): b.objects = [n for n in a.objects if n.startswith(kind)]
    e = next(o for o in b.objects if o.type == 'EMPTY')
    for o in b.objects: bpy.context.scene.collection.objects.link(o)
    e.location = at; e.rotation_euler.z = math.radians(rot); return e

# ------------------------------------------------------------------ plants
_tree = {}
def leaves(name, blobs, count, size, mt, seed=1):
    r = random.Random(seed); v, f = [], []; tot = sum(b[1] ** 2 for b in blobs)
    for c, rad, sq in blobs:
        for _ in range(int(count * rad * rad / tot)):
            d = Vector((r.gauss(0, 1), r.gauss(0, 1), r.gauss(0, 1))).normalized(); q = rad * (r.random() ** .28); p = Vector(c) + Vector((d.x * q, d.y * q, d.z * q * sq)) * (1 + .22 * noise.noise(d * 2.3 + Vector(c)))
            n = (d + Vector((r.gauss(0, .5), r.gauss(0, .5), r.gauss(.25, .5)))).normalized(); s = n.orthogonal().normalized(); s.rotate(Matrix.Rotation(r.random() * TAU, 3, n)); t = n.cross(s); z = size * r.uniform(.65, 1.3); b = len(v)
            v += [p - s * z * .32, p + t * z * .55 , p + s * z * .32, p - t * z * .55]; f.append((b, b + 1, b + 2, b + 3))
    return obj(name, v, f, mt, smooth=False)
def tree(kind, at, scale=1., rot=None):
    """round: lollipop crown · tall: slim column · cloud: several layers · palm"""
    if kind not in _tree or _tree[kind].name not in bpy.data.objects:
        with grab('Tree_' + kind, (0, 0, -200)) as g:
            if kind == 'round': tube([(0, 0, 0), (.03, .02, 1.2), (.0, .05, 2.6), (.05, 0, 3.6)], .11, 'trunk', rfn=lambda t: 1.25 - .7 * t); leaves('l', [((0, 0, 4.1), 1.75, .86)], 9000, .2, 'leaf1', 3)
            if kind == 'tall': tube([(0, 0, 0), (0, 0, 3), (0, 0, 6)], .11, 'trunk', rfn=lambda t: 1.2 - t); leaves('l', [((0, 0, 2.6 + i * .95), 1.0 - abs(i - 1.5) * .16, 1.1) for i in range(5)], 9000, .18, 'leaf2', 4)
            if kind == 'cloud':
                tube([(0, 0, 0), (.1, 0, 1.2), (.0, .1, 2.4), (.1, 0, 4.4)], .15, 'trunk', rfn=lambda t: 1.3 - .9 * t)
                for a, h, e in ((.3, 1.9, 1.5), (2.4, 2.2, 1.6), (4.3, 2.6, 1.3)): tube([(0, 0, h), (math.cos(a) * e * .5, math.sin(a) * e * .5, h + .7), (math.cos(a) * e, math.sin(a) * e, h + 1.5)], .07, 'trunk', rfn=lambda t: 1 - .6 * t)
                leaves('l', [((math.cos(.3) * 1.5, math.sin(.3) * 1.5, 3.7), 1.25, .62), ((math.cos(2.4) * 1.6, math.sin(2.4) * 1.6, 4.0), 1.3, .62), ((math.cos(4.3) * 1.3, math.sin(4.3) * 1.3, 4.4), 1.15, .62), ((.1, 0, 5.1), 1.45, .66)], 11000, .19, 'leaf0', 5)
            if kind == 'palm':
                tube([(0, 0, 0), (.25, 0, 2.5), (.35, 0, 5), (.25, 0, 7.4)], .13, 'trunk', rfn=lambda t: 1.35 - .5 * t); v, f = [], []
                for i in range(27):
                    a = TAU * i / 27 * 1.0 + (i % 3) * .2; el = [.75, .35, .0][i % 3]; d = Vector((math.cos(a), math.sin(a), 0)); s = Vector((-d.y, d.x, 0))
                    for k in range(44):
                        t = k / 43; c = Vector((.25, 0, 7.4)) + d * 2.9 * t + Vector((0, 0, el * 2.6 * t - 2.5 * t * t)); w = .75 * math.sin(math.pi * min(1, t * .9 + .1)) + .05
                        for q in (-1, 1): b = len(v); v += [c, c + d * .09, c + d * .3 + s * q * w - Vector((0, 0, w * .35)), ]; f.append((b, b + 1, b + 2))
                obj('fronds', v, f, 'leaf2', smooth=False)
        _tree[kind] = g.e
    return copy(_tree[kind], at, rnd.uniform(0, 360) if rot is None else rot, scale)
def shrubs(L, z, mt='leaf1', h=.5, dens=70, size=.11, seed=2):
    """Low planting filling a plan curve."""
    from mathutils.geometry import intersect_point_line
    xs, ys = [p.x for p in L], [p.y for p in L]; r = random.Random(seed); bl = []; n = len(L)
    def inside(x, y):
        c = False
        for i in range(n):
            a, b = L[i], L[i - 1]
            if (a.y > y) != (b.y > y) and x < (b.x - a.x) * (y - a.y) / (b.y - a.y) + a.x: c = not c
        return c
    area = (max(xs) - min(xs)) * (max(ys) - min(ys))
    for _ in range(int(area * 5) + 8):
        x, y = r.uniform(min(xs), max(xs)), r.uniform(min(ys), max(ys))
        if inside(x, y): bl.append(((x, y, z + h * r.uniform(.25, .5)), h * r.uniform(.5, .85), .9))
    if not bl: return
    k = max(1, len(bl) // 5 * 4); leaves('shrub', bl[:k], int(area * dens * 5), size, mt, seed)
    if bl[k:]: leaves('shrub', bl[k:], int(area * dens * 1.3), size, 'leaf3', seed + 1)
def reset_trees(): _tree.clear()
