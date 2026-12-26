"""Icon with a player in the hall. blender -b -P build_player_icon.py -- man|woman player|hall OUT.png SIZE SAMPLES"""
import bpy, sys, math, os, re
from mathutils import Vector as V, Matrix as M
who, layer, out, size, samples, *view = sys.argv[sys.argv.index('--') + 1:]; size = int(size)
here = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, here)
bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete()
S = bpy.context.scene

def mat(name, rgb, rough=.5, coat=0, glow=0, metal=0):
    m = bpy.data.materials.new(name); m.use_nodes = True; b = next(x for x in m.node_tree.nodes if x.type == 'BSDF_PRINCIPLED')
    b.inputs['Base Color'].default_value = (*rgb, 1); b.inputs['Roughness'].default_value = rough; b.inputs['Coat Weight'].default_value = coat; b.inputs['Metallic'].default_value = metal
    if glow: b.inputs['Emission Color'].default_value = (*rgb, 1); b.inputs['Emission Strength'].default_value = glow
    return m
def area(loc, at, power, sz, col=(1, 1, 1)):
    l = bpy.data.lights.new('L', 'AREA'); l.energy = power; l.size = sz; l.color = col; o = bpy.data.objects.new('L', l); S.collection.objects.link(o)
    o.location = loc; o.rotation_euler = (V(at) - V(loc)).to_track_quat('-Z', 'Y').to_euler()
def box(x0, x1, y0, y1, z0, z1, m):
    me = bpy.data.meshes.new('b'); me.from_pydata([(x, y, z) for z in (z0, z1) for x, y in ((x0, y0), (x1, y0), (x1, y1), (x0, y1))], [],
        [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]); me.materials.append(m)
    o = bpy.data.objects.new('b', me); S.collection.objects.link(o); return o
cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); S.collection.objects.link(cam); S.camera = cam; cam.data.sensor_width = 36
S.world = bpy.data.worlds.new('W'); S.world.use_nodes = True; bg = next(x for x in S.world.node_tree.nodes if x.type == 'BACKGROUND')

if layer == 'hall':
    wall, dado, floor = mat('Wall', (.16, .30, .62)), mat('Dado', (.02, .06, .20)), mat('Floor', (.42, .10, .05), .28, .3)
    line, blue, net, steel = mat('Line', (.95, .95, .95)), mat('Table', (.015, .12, .52), .25, .4), mat('Net', (.9, .92, .95)), mat('Steel', (.03, .04, .07), .4, 0, 0, .5)
    lamp, sky, beam = mat('Lamp', (1, .86, .62), glow=3.2), mat('Sky', (.30, .58, 1), glow=.75), mat('Beam', (.06, .12, .27))
    W, L, H = 7, 26, 5.6
    box(-W, W, -4, L, -.1, 0, floor); box(-W, W, L, L + .1, 0, H, wall); box(-W, W, L - .05, L, 0, 1.3, dado); box(-W, W, -4, L, H, H + .1, wall)
    for s in (-1, 1):
        box(min(s * W, s * (W + .1)), max(s * W, s * (W + .1)), -4, L, 0, H, wall); box(min(s * W, s * (W - .05)), max(s * W, s * (W - .05)), -4, L, 0, 1.3, dado)
        for i in range(7): box(min(s * (W - .04), s * W), max(s * (W - .04), s * W), -2 + i * 4, .9 + i * 4, 1.7, 4.7, sky)
        for i in range(7): box(s * 2.7 - .22, s * 2.7 + .22, -1 + i * 4, 1.6 + i * 4, H - .55, H - .45, lamp)
    for i in range(8): box(-W, W, -2.2 + i * 4, -1.95 + i * 4, H - .4, H, beam)
    for i in range(3): box(-2.2 + i * 1.8, -1.0 + i * 1.8, L - .08, L - .05, 2.0, 3.9, (mat('Banner%d' % i, ((1, .30, .02), (.02, .10, .45), (1, .30, .02))[i])))
    for x in (-3.4, 0, 3.4):
        for y in (4.4, 9.4, 14.6, 20):
            a, b = .76, 1.37
            box(x - a, x + a, y - b, y + b, .70, .76, blue)
            for q in ((x - a, x - a + .035, y - b, y + b), (x + a - .035, x + a, y - b, y + b), (x - a, x + a, y - b, y - b + .035), (x - a, x + a, y + b - .035, y + b), (x - .008, x + .008, y - b, y + b)): box(*q, .76, .763, line)
            box(x - a - .12, x + a + .12, y - .01, y + .01, .77, .9125, net)
            for sx in (-.6, .6):
                for sy in (-1, 1): box(x + sx - .03, x + sx + .03, y + sy - .03, y + sy + .03, 0, .7, steel)
    area((0, 6, H - .7), (0, 6, 0), 260, 9, (1, .86, .66)); area((0, 17, H - .7), (0, 17, 0), 260, 9, (1, .86, .66))
    cam.location = (.5, -2.6, 2.35); cam.rotation_euler = (V((0, 12, 1.75)) - cam.location).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = 27
    cam.data.dof.use_dof = True; cam.data.dof.focus_distance = 1.6; cam.data.dof.aperture_fstop = .8
    bg.inputs[0].default_value = (.5, .65, 1, 1); bg.inputs[1].default_value = .12
else:
    import player
    rig, parts = player.make(who); P = rig.pose.bones; up = lambda: bpy.context.view_layer.update(); up()
    Mw = rig.matrix_world; pos = lambda n: Mw @ P[n].head; h = pos('head').copy()
    clean = os.path.join(here, '../../Characters/textures/clean', player.SPECS[who]['clothes'] + '_diffuse.png')  # without the emblem
    if os.path.exists(clean):
        for ms in parts['clothes'].material_slots:
            for n in ms.material.node_tree.nodes:
                if n.type == 'TEX_IMAGE' and n.image and 'diffuse' in n.image.filepath: n.image = bpy.data.images.load(clean)
    # ---- the arm: elbow and wrist first, then the hand's own turn, then the fingers round the handle
    axis = V((.13, 0, .99)).normalized(); K = .0105                        # bat's direction; metres per bat unit (cm, a little large)
    blade = V((h.x - .235, h.y - .27, h.z + .05))
    front = V((.10, -1, .03)); front = (front - axis * front.dot(axis)).normalized(); side = axis.cross(front)  # the red side looks at the viewer; side = picture right
    d = V((-.60, -.02, .80)).normalized(); palm = (front - d * front.dot(d)).normalized()   # hand direction; the palm looks at the viewer too
    def turn(bone, R):                                                      # world rotation R about the bone's own head
        b = P[bone]; w = Mw @ b.matrix; p = w.to_translation(); b.matrix = Mw.inverted() @ (M.Translation(p) @ R.to_4x4() @ M.Translation(-p) @ w); up()
    def aim_hand():
        cd = pos('middle_01_r') - pos('hand_r'); cl = pos('index_01_r') - pos('pinky_01_r'); n0 = cl.cross(cd).normalized()
        F = lambda a, n: M((a, a.cross(n).normalized(), n)).transposed()
        cd = (cd - n0 * cd.dot(n0)).normalized(); turn('hand_r', F(d, palm) @ F(cd, n0).inverted())
    # the index knuckle sits behind the neck of the bat; that fixes the wrist
    aim_hand(); knuckle = blade - axis * (8.9 * K) - front * .024 - side * .012
    wrist = knuckle - (pos('index_01_r') - pos('hand_r'))
    # two-bone arm: the elbow hangs below the shoulder, a little outside
    sh, el, wr = pos('upperarm_r'), pos('lowerarm_r'), pos('hand_r'); l1, l2 = (el - sh).length, (wr - el).length
    n = wrist - sh; D = n.length; n.normalize(); a = (l1 * l1 - l2 * l2 + D * D) / (2 * D); rr = math.sqrt(max(0, l1 * l1 - a * a))
    out_ = V((-.12, 0, -1)); out_ = (out_ - n * out_.dot(n)).normalized(); E = sh + n * a + out_ * rr
    turn('upperarm_r', (el - sh).rotation_difference(E - sh).to_matrix())
    turn('lowerarm_r', (pos('hand_r') - pos('lowerarm_r')).rotation_difference(wrist - pos('lowerarm_r')).to_matrix())
    aim_hand()
    lat = palm.cross(d).normalized(); lat = lat if lat.dot(axis) > 0 else -lat; hinge = (lat * .45 + axis * .55).normalized()
    if d.cross(palm).dot(hinge) < 0: hinge = -hinge
    for f, ang in (('middle', (48, 78, 40)), ('ring', (50, 78, 40)), ('pinky', (52, 74, 40))):   # three fingers round the handle
        for n_, a in enumerate(ang): turn(f'{f}_0{n_ + 1}_r', M.Rotation(math.radians(a), 3, hinge))
    def reach(bones, goal, rounds=30):                                       # bends a finger until its tip is at the goal
        tip = lambda: Mw @ P[bones[-1]].tail
        for _ in range(rounds):
            for b in reversed(bones):
                o = pos(b); q = (tip() - o).rotation_difference(goal - o); q.angle = min(q.angle, .12) if q.angle < 3.2 else 0; turn(b, q.to_matrix())
        print('REACH', bones[0], round((tip() - goal).length * 1000, 1), 'mm')
    at = lambda x_, y_, z_: blade + side * (x_ * K) + axis * (y_ * K) + front * (z_ * K)
    for f, y_ in (('middle', -9.9), ('ring', -11.9), ('pinky', -13.7)):       # tips on the front of the handle
        reach([f'{f}_02_r', f'{f}_01_r'][::-1] + [f'{f}_03_r'], at(.35, y_, 1.95), 40)
    k_ = pos('index_01_r'); ln = sum((Mw @ P[f'index_0{q}_r'].tail - pos(f'index_0{q}_r')).length for q in (1, 2, 3))
    far = at(-6.1, -4.6, -1.35); far = k_ + (far - k_).normalized() * ln * .985
    reach(['index_01_r', 'index_02_r', 'index_03_r'], far)   # flat on the back, along the lower edge
    reach(['thumb_01_r', 'thumb_02_r', 'thumb_03_r'], at(-0.7, -6.4, 1.35))   # on the front, where the rubber begins
    turn('upperarm_l', M.Rotation(math.radians(32), 3, (0, 1, 0)))
    turn('neck_01', M.Rotation(math.radians(-1), 3, (0, 0, 1))); turn('head', M.Rotation(math.radians(-2), 3, (0, 0, 1)) @ M.Rotation(math.radians(-5), 3, (0, 1, 0)))
    print('WRIST', (pos('hand_r') - wrist).length, 'elbow', pos('lowerarm_r') - h)
    # ---- the bat of the plain icon: run its modelling part only
    src = open(os.path.join(here, 'build_icon.py')).read(); src = src[src.index('def mat('):src.index("bat.rotation_euler")]
    g = {'bpy': bpy, 'math': math, 'S': S}; exec(src, g); bat = g['bat']
    for o in [o for o in bat.children if o.name.startswith('Handle')]: bpy.data.objects.remove(o)
    prof = [(-6.2, 1.25, .85), (-7.4, 1.32, 1.08), (-9.5, 1.28, 1.12), (-12, 1.30, 1.12), (-14.5, 1.42, 1.16), (-16.4, 1.62, 1.22), (-17.0, 1.60, 1.18), (-17.2, 1.35, .95)]  # real size: 2.6 x 2.2 cm, flared
    n_ = 40; vs = []; fs = []; sq = lambda v: math.copysign(abs(v) ** .72, v)
    for y_, w_, d_ in prof: vs += [(w_ * sq(math.cos(2 * math.pi * q / n_)), y_, d_ * sq(math.sin(2 * math.pi * q / n_))) for q in range(n_)]
    for r_ in range(len(prof) - 1): fs += [(r_ * n_ + q, r_ * n_ + (q + 1) % n_, (r_ + 1) * n_ + (q + 1) % n_, (r_ + 1) * n_ + q) for q in range(n_)]
    fs += [tuple(range(n_)), tuple(reversed(range((len(prof) - 1) * n_, len(prof) * n_)))]
    me = bpy.data.meshes.new('Grip'); me.from_pydata(vs, [], fs); hd = bpy.data.objects.new('Grip', me); S.collection.objects.link(hd); hd.parent = bat
    for m_ in (g['NAVY'], g['ORANGE'], g['WOOD']): me.materials.append(m_)
    for p_ in me.polygons:
        p_.use_smooth = len(p_.vertices) == 4
        if len(p_.vertices) == 4: p_.material_index = 1 if p_.index % n_ in (7, 8, 11, 12, 27, 28, 31, 32) else 0
    x, z = side, front
    bat.matrix_world = M.Translation(blade) @ M((x, axis, z)).transposed().to_4x4() @ M.Scale(K, 4)
    t = V((h.x - .128, h.y, h.z + .092))  # low in the picture: the title stands above and behind
    cam.location = t + V((-.02, -2.6, .03)); cam.rotation_euler = (t - cam.location).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = 36 * 2.6 / .84
    area(t + V((-1.0, -1.5, .9)), t, 50, .7, (1, .95, .88)); area(t + V((1.3, -1.0, .2)), t, 12, 1.0, (.7, .82, 1))
    area(t + V((.9, 1.0, .7)), t, 16, .5, (1, .72, .4)); area(t + V((-1.0, 1.0, .5)), t, 26, .5, (.5, .72, 1))
    bg.inputs[0].default_value = (.6, .7, .9, 1); bg.inputs[1].default_value = .35; S.render.film_transparent = True
if view and layer != 'hall':  # close look at the grip: front | back | left | right
    c = blade - axis * .10; v = {'front': V((0, -1, 0)), 'back': V((0, 1, 0)), 'left': V((-1, -.25, 0)), 'right': V((1, -.4, 0))}[view[0]]
    cam.location = c + v; cam.rotation_euler = (-v).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = 105; area(c + v * .8 + V((0, 0, .5)), c, 8, .5)
S.render.engine = 'CYCLES'; S.cycles.samples = int(samples); S.cycles.use_denoising = True
try:
    p = bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type = 'OPTIX'; p.get_devices()
    for dv in p.devices: dv.use = True
    S.cycles.device = 'GPU'
except Exception as e: print('CPU', e)
S.view_settings.view_transform = 'Standard'; S.render.resolution_x = S.render.resolution_y = size; S.render.resolution_percentage = 100
S.render.image_settings.file_format = 'PNG'; S.render.image_settings.color_mode = 'RGBA'; S.render.filepath = out
if layer == 'hall' and view: S.render.resolution_y = int(view[0]); cam.data.lens = 21  # hall OUT WIDTH SAMPLES HEIGHT: wide picture for the store banner
bpy.ops.render.render(write_still=True)
