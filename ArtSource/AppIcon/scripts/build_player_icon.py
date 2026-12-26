"""Icon with a player in the hall. blender -b -P build_player_icon.py -- man|woman player|hall OUT.png SIZE SAMPLES"""
import bpy, sys, math, os, re
from mathutils import Vector as V, Matrix as M
who, layer, out, size, samples = sys.argv[sys.argv.index('--') + 1:]; size = int(size)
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
    axis = V((-.16, 0, .99)).normalized(); K = .0112                       # bat's direction; metres per bat unit (cm, a little large)
    blade = V((h.x - .245, h.y - .27, h.z + .06)); grip = blade - axis * (12.2 * K)
    d = V((-.62, -.12, .78)).normalized(); palm = V((-.05, -1, 0)); palm = (palm - d * palm.dot(d)).normalized(); lat = d.cross(palm).normalized()
    wrist = grip - d * (.078 if who.startswith('man') else .070) - palm * (.036 if who.startswith('man') else .030)
    def turn(bone, R):                                                      # world rotation R about the bone's own head
        b = P[bone]; w = Mw @ b.matrix; p = w.to_translation(); b.matrix = Mw.inverted() @ (M.Translation(p) @ R.to_4x4() @ M.Translation(-p) @ w); up()
    # two-bone arm: the elbow hangs below the shoulder, a little outside
    sh, el, wr = pos('upperarm_r'), pos('lowerarm_r'), pos('hand_r'); l1, l2 = (el - sh).length, (wr - el).length
    n = wrist - sh; D = n.length; n.normalize(); a = (l1 * l1 - l2 * l2 + D * D) / (2 * D); rr = math.sqrt(max(0, l1 * l1 - a * a))
    out_ = V((-.45, 0, -1)); out_ = (out_ - n * out_.dot(n)).normalized(); E = sh + n * a + out_ * rr
    turn('upperarm_r', (el - sh).rotation_difference(E - sh).to_matrix())
    turn('lowerarm_r', (pos('hand_r') - pos('lowerarm_r')).rotation_difference(wrist - pos('lowerarm_r')).to_matrix())
    cd = (pos('middle_01_r') - pos('hand_r')); cl = pos('index_01_r') - pos('pinky_01_r')
    n0 = cl.cross(cd).normalized(); l0 = cd.cross(n0).normalized(); F0 = M((cd.normalized(), l0, n0)).transposed(); F1 = M((d, d.cross(palm).normalized(), palm)).transposed()
    turn('hand_r', F1 @ F0.inverted())
    for f, ang in (('index', (52, 62, 38)), ('middle', (58, 68, 42)), ('ring', (62, 68, 42)), ('pinky', (64, 66, 40))):
        for i, a in enumerate(ang):
            b = f'{f}_0{i + 1}_r'; q = (Mw @ P[b].tail - pos(b)).normalized(); ax = q.cross(palm) if i == 0 else ax
            turn(b, M.Rotation(math.radians(a), 3, ax.normalized()))
    for i, a in enumerate((18, 28, 30)):
        b = f'thumb_0{i + 1}_r'; q = (Mw @ P[b].tail - pos(b)).normalized(); turn(b, M.Rotation(math.radians(a), 3, q.cross((d * .6 + palm * .8).normalized()).normalized()))
    turn('upperarm_l', M.Rotation(math.radians(32), 3, (0, 1, 0)))
    turn('neck_01', M.Rotation(math.radians(-1), 3, (0, 0, 1))); turn('head', M.Rotation(math.radians(-2), 3, (0, 0, 1)) @ M.Rotation(math.radians(-5), 3, (0, 1, 0)))
    print('WRIST', (pos('hand_r') - wrist).length, 'elbow', pos('lowerarm_r') - h)
    # ---- the bat of the plain icon: run its modelling part only
    src = open(os.path.join(here, 'build_icon.py')).read(); src = src[src.index('def mat('):src.index("bat.rotation_euler")]
    g = {'bpy': bpy, 'math': math, 'S': S}; exec(src, g); bat = g['bat']
    z = V((.16, -1, .05)); z = (z - axis * z.dot(axis)).normalized(); x = axis.cross(z)
    bat.matrix_world = M.Translation(blade) @ M((x, axis, z)).transposed().to_4x4() @ M.Scale(K, 4)
    t = V((h.x - .137, h.y, h.z + .02))
    cam.location = t + V((-.02, -2.6, .03)); cam.rotation_euler = (t - cam.location).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = 36 * 2.6 / .76
    area(t + V((-1.0, -1.5, .9)), t, 50, .7, (1, .95, .88)); area(t + V((1.3, -1.0, .2)), t, 12, 1.0, (.7, .82, 1))
    area(t + V((.9, 1.0, .7)), t, 16, .5, (1, .72, .4)); area(t + V((-1.0, 1.0, .5)), t, 26, .5, (.5, .72, 1))
    bg.inputs[0].default_value = (.6, .7, .9, 1); bg.inputs[1].default_value = .35; S.render.film_transparent = True
S.render.engine = 'CYCLES'; S.cycles.samples = int(samples); S.cycles.use_denoising = True
try:
    p = bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type = 'OPTIX'; p.get_devices()
    for dv in p.devices: dv.use = True
    S.cycles.device = 'GPU'
except Exception as e: print('CPU', e)
S.view_settings.view_transform = 'Standard'; S.render.resolution_x = S.render.resolution_y = size; S.render.resolution_percentage = 100
S.render.image_settings.file_format = 'PNG'; S.render.image_settings.color_mode = 'RGBA'; S.render.filepath = out
bpy.ops.render.render(write_still=True)
