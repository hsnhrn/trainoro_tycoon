"""CITY-001 step 2: shared pieces for the light furniture models (built on gamekit): plates, cushions, seat shells, legs,
screens, parts taken over from the earlier models, and moving parts. x = along, front = -y, z = up."""
import os, sys; sys.path.insert(0, os.path.dirname(__file__))
from gamekit import *
SRC = os.path.join(ROOT, 'ArtSource'); V = Vector
class F(Model):
    def __init__(s, name): super().__init__(name); s.groups = {}; s.g = None
    def add(s, verts, faces, cell='white', mat='City', out=None): super().add(verts, faces, cell, mat if s.g is None else f'{s.g}|{mat}', out)
    def group(s, name, pivot, parent=None): s.groups[name] = (V(pivot), parent); s.g = name
    def place(s, at, yaw, fn, scale=1.):
        """Runs fn and moves everything it added: turned by yaw degrees, then put at `at`."""
        n0 = {k: len(p[0]) for k, p in s.parts.items()}; fn(); c, q = math.cos(math.radians(yaw)), math.sin(math.radians(yaw)); a = V(at)
        for k, p in s.parts.items():
            for i in range(n0.get(k, 0), len(p[0])): v = p[0][i] * scale; p[0][i] = V((v.x * c - v.y * q, v.x * q + v.y * c, v.z)) + a
    # ---- shapes
    def plate(s, o, z0, z1, top='white', side=None, bev=.012, under=0., bottom=False, mat='City'):
        """A flat board with a plan outline (x, y); `under` pulls the lower edge in."""
        side = side or top; R = [[(x, y, z0) for x, y in (inset(o, under) if under else o)], [(x, y, z1 - bev) for x, y in o], [(x, y, z1) for x, y in inset(o, bev)]]
        n = len(o); v = [p for r in R for p in r]; f = []; c = []; up = sum(o[i][0] * o[(i + 1) % n][1] - o[(i + 1) % n][0] * o[i][1] for i in range(n)) > 0
        for i in range(2):
            for j in range(n): q = (i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j); f.append(q if up else q[::-1]); c.append(side if i == 0 else top)
        t = tuple(range(2 * n, 3 * n)); f.append(t if up else t[::-1]); c.append(top)
        if bottom: t = tuple(range(n)); f.append(t[::-1] if up else t); c.append(side)
        s.add(v, f, c, mat, False)
    def pad(s, x0, y0, x1, y1, z0, z1, cell, r=.06, e=.035, k=3, bottom=False):
        """A soft cushion."""
        o = rrect(x0, y0, x1, y1, r, k); e = min(e, (z1 - z0) * .45); R = [(e * .7, z0), (0, z0 + e), (0, z1 - e), (e * .4, z1 - e * .3), (e * 1.3, z1)]
        s.loft([[(x, y, z) for x, y in (inset(o, d) if d else o)] for d, z in R], cell, caps=(bottom, True), out=False)
    def turn(s, pts, at, cell='white', seg=12, top=True, mat='City', sq=1.):
        """A turned shape: pts = (radius, height)."""
        a = V(at); c = (lambda i, j: cell[min(i, len(cell) - 1)] if i >= 0 else cell[-1]) if isinstance(cell, (list, tuple)) else cell; n = len(pts)
        v = [a + V((r * math.cos(TAU * j / seg), r * sq * math.sin(TAU * j / seg), z)) for r, z in pts for j in range(seg)]; f = []; cs = []
        for i in range(n - 1):
            for j in range(seg): f.append((i * seg + j, i * seg + (j + 1) % seg, (i + 1) * seg + (j + 1) % seg, (i + 1) * seg + j)); cs.append(c(i, j) if callable(c) else c)
        if top: f.append(tuple((n - 1) * seg + j for j in range(seg))); cs.append(c(-2, 0) if callable(c) else c)
        s.add(v, f, cs, mat, False)
    def ribbon(s, path, o0, o1, z0, z1, cell='white', top=None, soft=0.):
        """A wall that follows a plan path, from o0 to o1 inwards; z1 may be a function of 0..1; soft rounds the top edge."""
        A = inset(path, o0, False) if o0 else path; B = inset(path, o1, False); n = len(path); h = z1 if callable(z1) else (lambda t: z1); top = top or cell; R = []
        for i in range(n):
            (ax, ay), (bx, by), z = A[i], B[i], h(i / (n - 1)); L = lambda t: (ax + (bx - ax) * t, ay + (by - ay) * t)
            R.append([(*L(0), z0), (*L(0), z - soft), (*L(.25), z), (*L(.75), z), (*L(1), z - soft), (*L(1), z0)] if soft else [(*L(0), z0), (*L(0), z), (*L(1), z), (*L(1), z0)])
        m = len(R[0]); s.loft(R, lambda i, j: top if i >= 0 and 0 < j < m - 2 else cell, caps=(True, True)) if top != cell else s.loft(R, cell)
    def ribs(s, path, n, w, d, z0, z1, cell, ends=.04):
        """Upright strips on the outside of a plan path (outside = right of the walking direction)."""
        L = [0.]
        for a, b in zip(path, path[1:]): L.append(L[-1] + math.dist(a, b))
        for i in range(n):
            t = L[-1] * (ends + (1 - 2 * ends) * i / (n - 1)); k = next((q for q in range(1, len(L)) if L[q] >= t), len(L) - 1); u = (t - L[k - 1]) / (L[k] - L[k - 1]); a, b = V(path[k - 1]), V(path[k]); p = a.lerp(b, u); e = (b - a).normalized(); nn = V((e.y, -e.x))
            q = [p - e * w / 2 - nn * .01, p - e * w / 2 + nn * d, p + e * w / 2 + nn * d, p + e * w / 2 - nn * .01]; v = [(x.x, x.y, z) for z in (z0, z1) for x in q]; s.add(v, [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (4, 5, 6, 7)], cell, 'City', False)
    def shell(s, prof, w, t=.02, dip=.02, inner='blue', outer='white', x=0.):
        """A bent seat shell: prof = side line (y, z) from the front edge over the seat to the top of the back, w = widths; dip = hollow."""
        n = len(prof); R = []
        for i in range(n):
            a, b = V(prof[max(0, i - 1)]), V(prof[min(n - 1, i + 1)]); d = (b - a).normalized(); nn = V((-d.y, d.x)); p = V(prof[i]); h = w[i] / 2
            e = 1 if i == n - 1 else 0; q = 0 if e else dip # the top edge: flat across and higher in the middle
            f = lambda u, k, up=0.: (x + u, p.x + nn.x * k + d.x * up, p.y + nn.y * k + d.y * up); R.append([f(-h, 0, -.03 * e), f(-h * .45, -q), f(h * .45, -q), f(h, 0, -.03 * e), f(h * .45, -q - t), f(-h * .45, -q - t)])
        v = [q for r in R for q in r]; F_ = []; c = []
        for i in range(n - 1):
            for j in range(6): F_.append((i * 6 + j, (i + 1) * 6 + j, (i + 1) * 6 + (j + 1) % 6, i * 6 + (j + 1) % 6)); c.append(inner if j < 3 else outer)
        F_ += [(0, 1, 2, 3, 4, 5), tuple((n - 1) * 6 + j for j in range(6))[::-1]]; c += [outer, outer]
        k = F_[1]; vv = [V(q) for q in v]; nrm = (vv[k[1]] - vv[k[0]]).cross(vv[k[2]] - vv[k[1]]) # the seat looks up
        if nrm.z < 0: F_ = [q[::-1] for q in F_]
        s.add(v, F_, c, 'City', False)
    def tub(s, r, z0, z1, a0, a1, cell, inner=None, t=.022, seg=8, low=.45, sq=1.):
        """A round chair back from angle a0 to a1 (degrees), lower at its ends."""
        R = []
        for i in range(seg + 1):
            u = i / seg; a = math.radians(a0 + (a1 - a0) * u); h = z0 + (z1 - z0) * (low + (1 - low) * math.sin(math.pi * u) ** .6); c, q = math.cos(a), math.sin(a) * sq; R.append([(c * r, q * r, z0), (c * r * 1.03, q * r * 1.03, h), (c * (r - t), q * (r - t), h), (c * (r - t), q * (r - t), z0)])
        s.loft(R, (lambda i, j: inner if i >= 0 and j == 2 else cell) if inner else cell)
    def board(s, x0, z0, x1, z1, y0, y1, frame='white', face='glass', r=.05, rim=.02, k=4, back=False, deep=.004):
        """A rounded panel standing up: a frame with a face just in front of it (front at y0)."""
        o = rrect(x0, z0, x1, z1, r, k); s.slab(o, y0 + deep, y1, frame, back=back); s.slab(inset(o, rim), y0, y0, face, side=False, back=False)
    def bar(s, x0, z0, x1, z1, y, cell, ny=-1):
        """A flat strip on a face (front view)."""
        s.add([(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)], [(0, 1, 2, 3)], cell, 'City', (0, ny, 0))
    def screen(s, x, y, w, h, z, z0, frame='white', face='glass', yaw=0):
        """A computer screen on a round foot; looks to -y (yaw 180: to +y)."""
        def f(): s.turn([(.11, 0), (.10, .012)], (0, .03, 0), 'charcoal', 8, sq=.8); s.box((.035, .02, z - z0 + .06), (0, .045, (z - z0 + .06) / 2 + .01), 'metal', bottom=False); s.board(-w / 2, z - z0, w / 2, z - z0 + h, -.012, .02, frame, face, .03, .012, 3, back=True); s.bar(-w * .38, z - z0 + h * .62, -w * .02, z - z0 + h * .8, -.014, 'blue'); s.bar(-w * .38, z - z0 + h * .3, w * .2, z - z0 + h * .36, -.014, 'glowT'); s.bar(-w * .38, z - z0 + h * .18, w * .05, z - z0 + h * .24, -.014, 'light')
        s.place((x, y, z0), yaw, f)
    def keys(s, x, y, z, w=.42, mouse=.3): s.box((w, .14, .014), (x, y, z + .007), 'charcoal', bottom=False); s.bar2(x - w * .46, y - .055, x + w * .46, y + .055, z + .0155, 'light'); mouse and s.box((.055, .09, .022), (x + mouse, y, z + .011), 'orange', bevel=.01)
    def bar2(s, x0, y0, x1, y1, z, cell): s.add([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], [(0, 1, 2, 3)], cell, 'City', (0, 0, 1))
    def chair(s, seat='orange', back='white', r=.215, seg=10, h=.45, top=.76, foot='white'):
        """A tulip chair looking to -y, its seat at h."""
        s.turn([(.17, 0), (.165, .014), (.04, .04), (.028, .2), (.05, h - .06), (.12, h - .045)], (0, 0, 0), foot, seg, top=False); s.turn([(r * .75, h - .045), (r * .95, h - .03), (r * .97, h - .012), (r * .86, h)], (0, 0, 0), seat, seg); s.tub(r, h - .04, top, -20, 200, back, seat)
    def office(s, seat='blue', back='white', h=.46, top=.88):
        """A desk chair looking to -y: five short arms on castors, a round seat and a bent back."""
        for i in range(5): a = TAU * i / 5 + .3; c, q = math.cos(a), math.sin(a); s.tube([(0, 0, .09), (c * .22, q * .22, .055)], .02, 'metal', seg=4, caps=False); s.box((.045, .045, .05), (c * .222, q * .222, .025), 'dark', bottom=False)
        s.cyl(.028, h - .14, (0, 0, h / 2 + .02), 'metal', seg=6, caps=(False, False)); s.turn([(.1, h - .09), (.21, h - .05), (.225, h - .02), (.20, h)], (0, 0, 0), ['charcoal', seat, seat, seat], 12); s.tub(.232, h + .06, top, 25, 155, back, seat, low=.6, seg=6); s.box((.05, .02, .14), (0, .235, h + .04), 'metal')
    def cup(s, x, y, z, cell='orange', h=.085, r=.036): s.turn([(r * .8, 0), (r, h), (r * .8, h), (r * .8, h * .8)], (x, y, z), [cell, cell, 'soil'], 7)
    def book(s, x, y0, y1, z0, h, w, cell): s.box((w, y1 - y0, h), (x, (y0 + y1) / 2, z0 + h / 2), cell, bottom=False)
    # ---- parts of the earlier models
    def old(s, file, colours, group=None):
        """Takes parts of an earlier model over: colours = {part: palette colour | f(lo, hi) -> colour or None (leave out) | ('mat', name)}."""
        for part, comps in source(file).items():
            if group is None and '|' in part: continue
            if group is not None: 
                if not part.startswith(group + '|'): continue
                part = part.split('|')[1]
            c = colours.get(part)
            if c is None: continue
            for vv, ff, uvs, lo, hi in comps:
                if isinstance(c, tuple): s.raw(c[1], vv, ff, uvs); continue
                k = c(lo, hi) if callable(c) else c
                if not k: continue
                if plain_box(vv, lo, hi): s.box([b - a for a, b in zip(lo, hi)], [(a + b) / 2 for a, b in zip(lo, hi)], k); continue
                s.add(vv, ff, k, 'City', False)
    def raw(s, mat, vv, ff, uvs):
        """Geometry that keeps its own picture (UVs)."""
        P = s.parts.setdefault(mat if s.g is None else f'{s.g}|{mat}', ([], [], [])); b = len(P[0]); P[0].extend(V(v) for v in vv)
        for f, u in zip(ff, uvs): P[1].append(tuple(b + j for j in f)); P[2].append(u)
    # ---- size and export
    def bounds(s): P = [v for k, p in s.parts.items() for v in p[0]]; return [min(v[i] for v in P) for i in range(3)], [max(v[i] for v in P) for i in range(3)]
    def fit(s, lo, hi, most=.05):
        """Stretches the model a little so that its size and place are exactly the earlier model's. Tells when it is far off."""
        a, b = s.bounds(); far = [i for i in range(3) if abs(a[i] - lo[i]) > most or abs(b[i] - hi[i]) > most]
        if far: print(f'   !! {s.name}: size off on {["xyz"[i] for i in far]}: {[round(x, 2) for x in a]} {[round(x, 2) for x in b]} wanted {[round(x, 2) for x in lo]} {[round(x, 2) for x in hi]}')
        for k, p in s.parts.items():
            for v in p[0]:
                for i in range(3): v[i] = lo[i] + (v[i] - a[i]) * (hi[i] - lo[i]) / max(1e-6, b[i] - a[i])
        return not far
    def build(s, angle=42):
        """Models with moving parts are stored with y up already (as the earlier ones): Blender's own baking turns nested parts wrongly."""
        up = (lambda p: V((p.x, p.z, -p.y))) if s.groups else (lambda p: p)
        root = bpy.data.objects.new(s.name, None); bpy.context.scene.collection.objects.link(root); s.root = root; E = {}; s.objs = [root]
        for g, (piv, par) in s.groups.items(): e = bpy.data.objects.new(f'{s.name}_{g}', None); bpy.context.scene.collection.objects.link(e); e.parent = E[par] if par else root; e.location = up(piv - (s.groups[par][0] if par else V((0, 0, 0)))); E[g] = e; s.objs.append(e)
        for key, (v, f, c) in s.parts.items():
            g, mat = key.split('|') if '|' in key else (None, key); off = s.groups[g][0] if g else V((0, 0, 0)); n = '_'.join(q for q in (s.name, g, mat) if q)
            me = bpy.data.meshes.new(n); me.from_pydata([tuple(up(p - off)) for p in v], [], f); me.update(); u = me.uv_layers.new(name='UVMap')
            for p in me.polygons:
                q = c[p.index]
                for j, l in enumerate(p.loop_indices): u.data[l].uv = q[j] if isinstance(q, (list, tuple)) else uv(q) if q in CELL else (.5, .5)
            bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.triangulate(bm, faces=[x for x in bm.faces if len(x.verts) > 4]); bmesh.ops.dissolve_degenerate(bm, dist=1e-5, edges=bm.edges); bmesh.ops.delete(bm, geom=[x for x in bm.verts if not x.link_faces], context='VERTS'); bm.to_mesh(me); bm.free()
            me.shade_smooth(); me.set_sharp_from_angle(angle=math.radians(angle)); o = bpy.data.objects.new(n, me); bpy.context.scene.collection.objects.link(o); o.parent = E[g] if g else root; me.materials.append(preview(mat)); s.objs.append(o)
        if s.groups: root.rotation_euler.x = math.radians(90)
        return root
    def export(s, path):
        bpy.ops.object.select_all(action='DESELECT')
        for o in s.objs: o.select_set(True)
        bpy.context.view_layer.objects.active = s.root; flat = not s.groups; turned = s.root.rotation_euler.x; s.root.rotation_euler.x = 0.
        bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'}, global_scale=1, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y',
                                 use_space_transform=flat, bake_space_transform=flat, use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='AUTO'); s.root.rotation_euler.x = turned
def plain_box(v, lo, hi):
    """A small box with bevelled edges (24 corners, 4 on every side): drawn as a plain box, 44 -> 12 triangles."""
    return len(v) == 24 and sorted(b - a for a, b in zip(lo, hi))[1] < .45 and all(sum(abs(p[i] - e[i]) < 2e-4 for p in v) == 4 for i in range(3) for e in (lo, hi))
_src = {}
def source(file):
    """An earlier model as {part: [(vertices, faces, uvs, lo, hi) for every loose piece]}; parts of a moving group are 'Group|Part'."""
    if file in _src: return _src[file]
    before = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=os.path.join(SRC, file + '.fbx')); bpy.context.view_layer.update(); new = [o for o in bpy.data.objects if o not in before]; R = {}; name = file.split('/')[-1]
    for o in new:
        if o.type != 'MESH': continue
        q = o.name.split('.')[0][len(name) + 1:].split('_'); key = q[-1] if len(q) == 1 else f'{q[0]}|{q[-1]}'; me = o.data; W = o.matrix_world; par = list(range(len(me.vertices))); rep = {}; same = [rep.setdefault(tuple(round(c, 4) for c in v.co), v.index) for v in me.vertices]
        def find(i):
            while par[i] != i: par[i] = par[par[i]]; i = par[i]
            return i
        for e in me.edges: a, b = find(same[e.vertices[0]]), find(same[e.vertices[1]]); par[a] = b
        G = {}
        for p in me.polygons: G.setdefault(find(same[p.vertices[0]]), []).append(p)
        uvl = me.uv_layers.active; L = R.setdefault(key, [])
        for polys in G.values():
            ids = {}; ff = []; uu = []
            for p in polys: ff.append(tuple(ids.setdefault(same[i], len(ids)) for i in p.vertices)); uu.append([tuple(uvl.data[l].uv) for l in p.loop_indices] if uvl else [(.5, .5)] * len(p.vertices))
            keep = [k for k, f in enumerate(ff) if len(set(f)) == len(f)]; vv = [W @ me.vertices[i].co for i in ids]; L.append((vv, [ff[k] for k in keep], [uu[k] for k in keep], [min(v[i] for v in vv) for i in range(3)], [max(v[i] for v in vv) for i in range(3)]))
    for o in new: bpy.data.objects.remove(o)
    _src[file] = R; return R
def arc(cx, cy, rx, ry, a0, a1, n): return [(cx + rx * math.cos(math.radians(a0 + (a1 - a0) * i / n)), cy + ry * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]
