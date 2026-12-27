"""ART-033: people, bats, trophy, hall and light for the game's picture scenes. Built on the app icon's scripts (ART-030).
People: MakeHuman CC0 parts through MPFB; everything else is modelled here. Metres, people look towards -Y."""
import bpy, sys, os, math
from mathutils import Vector as V, Matrix as M
HERE = os.path.dirname(os.path.abspath(__file__)); ICON = os.path.join(HERE, '../../AppIcon/scripts'); sys.path.insert(0, ICON)
import player
CLEAN = os.path.join(HERE, '../../Characters/textures/clean')
C = lambda s, h, cl, sk, m, eb, la, **k: dict(macro=m, skin=sk, hair=h, clothes=cl, eyebrows=eb, lashes=la, **k)
race = lambda a, s, c: dict(african=a, asian=s, caucasian=c)
player.SPECS.update({
    'ana': C(0, 'long01', 'female_casualsuit01', 'young_caucasian_female', dict(gender=0, age=.46, muscle=.55, weight=.45, height=.52, proportions=.9, race=race(.1, .2, .7)), 'eyebrow001', 'eyelashes02'),
    'mei': C(0, 'long01', 'female_casualsuit01', 'young_asian_female', dict(gender=0, age=.45, muscle=.5, weight=.42, height=.45, proportions=.9, race=race(.02, .93, .05)), 'eyebrow001', 'eyelashes02'),
    'zoe': C(0, 'afro01', 'female_casualsuit01', 'young_african_female', dict(gender=0, age=.46, muscle=.55, weight=.48, height=.52, proportions=.9, race=race(.9, .02, .08)), 'eyebrow003', 'eyelashes02'),
    'ben': C(1, 'short04', 'male_casualsuit04', 'young_caucasian_male', dict(gender=1, age=.48, muscle=.62, weight=.45, height=.6, proportions=.85, race=race(.1, .15, .75)), 'eyebrow001', 'eyelashes01'),
    'kofi': C(1, 'short01', 'male_casualsuit04', 'young_african_male', dict(gender=1, age=.46, muscle=.65, weight=.45, height=.62, proportions=.9, race=race(.8, .05, .15)), 'eyebrow001', 'eyelashes01'),
    'ken': C(1, 'short04', 'male_casualsuit04', 'young_asian_male', dict(gender=1, age=.47, muscle=.58, weight=.44, height=.55, proportions=.9, race=race(.02, .93, .05)), 'eyebrow001', 'eyelashes01'),
    'walter': C(1, 'short02', 'male_casualsuit04', 'old_caucasian_male', dict(gender=1, age=.85, muscle=.45, weight=.6, height=.52, proportions=.6, race=race(.05, .05, .9)), 'eyebrow001', 'eyelashes01'),
})
TINT = {'mei': (.12, .12, .14), 'ben': (2.2, 1.35, .75), 'walter': (1.9, 2.0, 2.2)}
S = None

def reset():
    global S
    bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(); S = bpy.context.scene
    cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); S.collection.objects.link(cam); S.camera = cam; cam.data.sensor_width = 36
    S.world = bpy.data.worlds.new('W'); S.world.use_nodes = True
    return S
def background(rgb, power):
    n = next(x for x in S.world.node_tree.nodes if x.type == 'BACKGROUND'); n.inputs[0].default_value = (*rgb, 1); n.inputs[1].default_value = power
def mat(name, rgb, rough=.5, coat=0, glow=0, metal=0):
    m = bpy.data.materials.new(name); m.use_nodes = True; b = next(x for x in m.node_tree.nodes if x.type == 'BSDF_PRINCIPLED')
    b.inputs['Base Color'].default_value = (*rgb, 1); b.inputs['Roughness'].default_value = rough; b.inputs['Coat Weight'].default_value = coat; b.inputs['Metallic'].default_value = metal
    if glow: b.inputs['Emission Color'].default_value = (*rgb, 1); b.inputs['Emission Strength'].default_value = glow
    return m
def area(loc, at, power, sz, col=(1, 1, 1)):
    l = bpy.data.lights.new('L', 'AREA'); l.energy = power; l.size = sz; l.color = col; o = bpy.data.objects.new('L', l); S.collection.objects.link(o)
    o.location = loc; o.rotation_euler = (V(at) - V(loc)).to_track_quat('-Z', 'Y').to_euler(); return o
def look(loc, at, lens):
    c = S.camera; c.location = loc; c.rotation_euler = (V(at) - V(loc)).to_track_quat('-Z', 'Y').to_euler(); c.data.lens = lens
def lathe(name, prof, m, n=96):
    vs = [(r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n), z) for r, z in prof for i in range(n)]
    fs = [(a * n + i, a * n + (i + 1) % n, (a + 1) * n + (i + 1) % n, (a + 1) * n + i) for a in range(len(prof) - 1) for i in range(n)]
    me = bpy.data.meshes.new(name); me.from_pydata(vs, [], fs); me.materials.append(m)
    for p in me.polygons: p.use_smooth = True
    o = bpy.data.objects.new(name, me); S.collection.objects.link(o); return o

class Person:
    def __init__(s, who, at=(0, 0), turn=0, face=None):
        """turn: degrees round the vertical, + = to the picture's right. face: expression targets."""
        smile = dict(player.SMILE); player.SMILE.clear(); player.SMILE.update(face if face is not None else smile)
        s.rig, s.parts = player.make(who); player.SMILE.clear(); player.SMILE.update(smile)
        clean = os.path.join(CLEAN, player.SPECS[who]['clothes'] + '_diffuse.png')
        if os.path.exists(clean):
            for ms in s.parts['clothes'].material_slots:
                for n in ms.material.node_tree.nodes:
                    if n.type == 'TEX_IMAGE' and n.image and 'diffuse' in n.image.filepath: n.image = bpy.data.images.load(clean, check_existing=True)
        if who in TINT:                                                          # darker or lighter hair than the texture
            for ms in s.parts['hair'].material_slots:
                nt = ms.material.node_tree; b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'); inp = b.inputs['Base Color']
                if inp.links:
                    mix = nt.nodes.new('ShaderNodeVectorMath'); mix.operation = 'MULTIPLY'; mix.inputs[1].default_value = TINT[who]; src = inp.links[0].from_socket
                    nt.links.new(src, mix.inputs[0]); nt.links.new(mix.outputs[0], inp)
        s.rig.location = (at[0], at[1], s.rig.location.z); s.rig.rotation_euler.z = math.radians(turn); s.P = s.rig.pose.bones; s.up()
        s.h = s.pos('head').copy()
    def up(s): bpy.context.view_layer.update(); s.W = s.rig.matrix_world
    def pos(s, n): return s.W @ s.P[n].head
    def turn(s, bone, R):
        b = s.P[bone]; w = s.W @ b.matrix; p = w.to_translation(); b.matrix = s.W.inverted() @ (M.Translation(p) @ R.to_4x4() @ M.Translation(-p) @ w); s.up()
    def tilt(s, bone, deg, axis): s.turn(bone, M.Rotation(math.radians(deg), 3, axis))
    def local(s, v): return s.W.to_3x3().normalized() @ V(v)                     # direction in the person's own frame (x = their left)
    def aim_hand(s, k, d, palm):
        cd = s.pos('middle_01_' + k) - s.pos('hand_' + k); cl = s.pos('index_01_' + k) - s.pos('pinky_01_' + k)
        n0 = (cl.cross(cd) if k == 'r' else cd.cross(cl)).normalized(); d = d.normalized(); palm = (palm - d * palm.dot(d)).normalized()
        F = lambda a, n: M((a, a.cross(n).normalized(), n)).transposed()
        cd = (cd - n0 * cd.dot(n0)).normalized(); s.turn('hand_' + k, F(d, palm) @ F(cd, n0).inverted())
    def arm(s, k, wrist, pole):
        """Two-bone arm: the wrist at a world point, the elbow towards the direction pole."""
        s.tilt_clavicle(k, wrist); a, b, c = 'upperarm_' + k, 'lowerarm_' + k, 'hand_' + k
        sh, el, wr = s.pos(a), s.pos(b), s.pos(c); l1, l2 = (el - sh).length, (wr - el).length
        n = wrist - sh; D = min(n.length, (l1 + l2) * .985); n.normalize(); wrist = sh + n * D
        q = (l1 * l1 - l2 * l2 + D * D) / (2 * D); rr = math.sqrt(max(0, l1 * l1 - q * q)); o = V(pole); o = (o - n * o.dot(n)).normalized(); E = sh + n * q + o * rr
        s.turn(a, (el - sh).rotation_difference(E - sh).to_matrix()); s.turn(b, (s.pos(c) - s.pos(b)).rotation_difference(wrist - s.pos(b)).to_matrix())
        return wrist
    def tilt_clavicle(s, k, wrist):
        up = (wrist - s.pos('upperarm_' + k)).normalized().z                       # a raised arm lifts the shoulder
        if up > .2: s.turn('clavicle_' + k, M.Rotation(math.radians(24 * up), 3, s.local((0, -1, 0)) if k == 'l' else s.local((0, 1, 0))))
    def fingers(s, k, angles, thumb=(0, 0)):
        d = (s.pos('middle_01_' + k) - s.pos('hand_' + k)).normalized(); cl = s.pos('index_01_' + k) - s.pos('pinky_01_' + k)
        palm = (cl.cross(d) if k == 'r' else d.cross(cl)).normalized(); hinge = d.cross(palm).normalized()
        for j, f in enumerate(('index', 'middle', 'ring', 'pinky')):
            b = f'{f}_01_{k}'; now = (s.W @ s.P[b].tail - s.pos(b)).normalized(); s.turn(b, now.rotation_difference((d - hinge * (j - 1.5) * .02).normalized()).to_matrix())   # close the gaps first
            for i, a in enumerate(angles): s.turn(f'{f}_0{i + 1}_{k}', M.Rotation(math.radians(a), 3, hinge))
        if any(thumb):
            across = (s.pos('pinky_01_' + k) - s.pos('index_01_' + k)).normalized()
            for i, a in enumerate(thumb):
                b = f'thumb_0{i + 1}_{k}'; t = (s.W @ s.P[b].tail - s.pos(b)).normalized(); ax = t.cross((across + palm * .55).normalized()).normalized(); s.turn(b, M.Rotation(math.radians(a), 3, ax))
    def fist(s, k, wrist, pole, d=(0, 0, 1), palm=(0, -1, 0)):
        s.arm(k, V(wrist), pole); s.aim_hand(k, V(d), V(palm)); s.fingers(k, (84, 98, 70))
        m, i = s.pos('middle_02_' + k), s.pos('index_02_' + k); t = V(palm).normalized(); s.reach(['thumb_01_' + k, 'thumb_02_' + k, 'thumb_03_' + k], m * .75 + i * .25 + t * .012 - V(d).normalized() * .022)
    def reach(s, bones, goal, rounds=30):
        tip = lambda: s.W @ s.P[bones[-1]].tail
        for _ in range(rounds):
            for b in reversed(bones):
                o = s.pos(b); q = (tip() - o).rotation_difference(goal - o); q.angle = min(q.angle, .12) if q.angle < 3.2 else 0; s.turn(b, q.to_matrix())
    def hold_bat(s, blade, axis, front, pole=(-.12, 0, -1)):
        """The right hand's grip of the app icon: blade = centre of the blade, axis = handle to blade, front = where the red side looks."""
        K = .0105; blade = V(blade); axis = V(axis).normalized(); front = V(front); front = (front - axis * front.dot(axis)).normalized(); side = axis.cross(front)
        d = (side * -.70 + axis * .71 + front * .03).normalized(); palm = (front - d * front.dot(d)).normalized()
        s.aim_hand('r', d, palm); knuckle = blade - axis * (8.9 * K) - front * .024 - side * .012; wrist = knuckle - (s.pos('index_01_r') - s.pos('hand_r'))
        got = s.arm('r', wrist, pole); blade += got - wrist; s.aim_hand('r', d, palm)
        lat = palm.cross(d).normalized(); lat = lat if lat.dot(axis) > 0 else -lat; hinge = (lat * .45 + axis * .55).normalized()
        if d.cross(palm).dot(hinge) < 0: hinge = -hinge
        for f, ang in (('middle', (48, 78, 40)), ('ring', (50, 78, 40)), ('pinky', (52, 74, 40))):
            for i, a in enumerate(ang): s.turn(f'{f}_0{i + 1}_r', M.Rotation(math.radians(a), 3, hinge))
        at = lambda x, y, z: blade + side * (x * K) + axis * (y * K) + front * (z * K)
        for f, y in (('middle', -9.9), ('ring', -11.9), ('pinky', -13.7)): s.reach([f'{f}_01_r', f'{f}_02_r', f'{f}_03_r'], at(.35, y, 1.95), 40)
        k = s.pos('index_01_r'); ln = sum((s.W @ s.P[f'index_0{q}_r'].tail - s.pos(f'index_0{q}_r')).length for q in (1, 2, 3)); far = at(-6.1, -4.6, -1.35)
        s.reach(['index_01_r', 'index_02_r', 'index_03_r'], k + (far - k).normalized() * ln * .985); s.reach(['thumb_01_r', 'thumb_02_r', 'thumb_03_r'], at(-.7, -6.4, 1.35))
        b = bat(); b.matrix_world = M.Translation(blade) @ M((side, axis, front)).transposed().to_4x4() @ M.Scale(K, 4); return b

def bat():
    src = open(os.path.join(ICON, 'build_icon.py')).read(); src = src[src.index('def mat('):src.index("bat.rotation_euler")]
    g = {'bpy': bpy, 'math': math, 'S': S}; exec(src, g); b = g['bat']
    for o in [o for o in b.children if o.name.startswith('Handle')]: bpy.data.objects.remove(o)
    prof = [(-6.2, 1.25, .85), (-7.4, 1.32, 1.08), (-9.5, 1.28, 1.12), (-12, 1.30, 1.12), (-14.5, 1.42, 1.16), (-16.4, 1.62, 1.22), (-17.0, 1.60, 1.18), (-17.2, 1.35, .95)]
    n = 40; vs = []; fs = []; sq = lambda v: math.copysign(abs(v) ** .72, v)
    for y, w, d in prof: vs += [(w * sq(math.cos(2 * math.pi * q / n)), y, d * sq(math.sin(2 * math.pi * q / n))) for q in range(n)]
    for r in range(len(prof) - 1): fs += [(r * n + q, r * n + (q + 1) % n, (r + 1) * n + (q + 1) % n, (r + 1) * n + q) for q in range(n)]
    fs += [tuple(range(n)), tuple(reversed(range((len(prof) - 1) * n, len(prof) * n)))]
    me = bpy.data.meshes.new('Grip'); me.from_pydata(vs, [], fs); h = bpy.data.objects.new('Grip', me); S.collection.objects.link(h); h.parent = b
    for m in (g['NAVY'], g['ORANGE'], g['WOOD']): me.materials.append(m)
    for p in me.polygons:
        p.use_smooth = len(p.vertices) == 4
        if len(p.vertices) == 4: p.material_index = 1 if p.index % n in (7, 8, 11, 12, 27, 28, 31, 32) else 0
    return b

def render(out, w, h, samples, clear=True):
    S.render.engine = 'CYCLES'; S.cycles.samples = samples; S.cycles.use_denoising = True
    p = bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type = 'OPTIX'; p.get_devices()
    for d in p.devices: d.use = d.type == 'OPTIX'
    S.cycles.device = 'GPU'; S.view_settings.view_transform = 'Standard'; S.render.film_transparent = clear; S.render.use_persistent_data = False
    S.render.resolution_x, S.render.resolution_y, S.render.resolution_percentage = w, h, 100
    S.render.image_settings.file_format = 'PNG'; S.render.image_settings.color_mode = 'RGBA'; S.render.filepath = out; bpy.ops.render.render(write_still=True)
