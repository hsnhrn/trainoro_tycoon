"""App icon foreground (bat + ball, transparent). blender -b -P build_icon.py -- OUT.png [size] ; also saves AppIcon.blend."""
import bpy, math, sys, os
from mathutils import Matrix
out = sys.argv[sys.argv.index('--') + 1]; size = int(sys.argv[sys.argv.index('--') + 2])
bpy.ops.wm.read_factory_settings(use_empty=True)
S = bpy.context.scene

def mat(name, rgb, rough, coat=0.0, wood=False):
    m = bpy.data.materials.new(name); m.use_nodes = True
    n = m.node_tree.nodes; b = next(x for x in n if x.type == 'BSDF_PRINCIPLED')
    b.inputs['Base Color'].default_value = (*rgb, 1); b.inputs['Roughness'].default_value = rough
    b.inputs['Coat Weight'].default_value = coat; b.inputs['Coat Roughness'].default_value = 0.15
    if wood:
        w = n.new('ShaderNodeTexNoise'); w.inputs['Scale'].default_value = 3; w.inputs['Detail'].default_value = 6
        mp = n.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (9, 0.6, 9); tc = n.new('ShaderNodeTexCoord')
        r = n.new('ShaderNodeValToRGB'); r.color_ramp.elements[0].color = (0.50, 0.24, 0.08, 1); r.color_ramp.elements[1].color = (0.80, 0.50, 0.22, 1)
        r.color_ramp.elements[0].position = .35; r.color_ramp.elements[1].position = .65
        L = m.node_tree.links; L.new(tc.outputs['Object'], mp.inputs['Vector']); L.new(mp.outputs['Vector'], w.inputs['Vector'])
        L.new(w.outputs[0], r.inputs['Fac']); L.new(r.outputs['Color'], b.inputs['Base Color'])
    return m

RED = mat('Rubber', (0.72, 0.012, 0.018), 0.38, 0.25)
WOOD = mat('Wood', (0.7, 0.4, 0.17), 0.45, 0.3, True)
NAVY = mat('Navy', (0.012, 0.035, 0.12), 0.4, 0.3)
ORANGE = mat('Orange', (1.0, 0.27, 0.02), 0.4, 0.3)
BALL = mat('Ball', (0.92, 0.92, 0.90), 0.35, 0.2)
bat = bpy.data.objects.new('Bat', None); S.collection.objects.link(bat)

def slab(name, pts, z0, z1, bevel, m):
    me = bpy.data.meshes.new(name); n = len(pts)
    me.from_pydata([(x, y, z0) for x, y in pts] + [(x, y, z1) for x, y in pts], [],
                   [tuple(reversed(range(n))), tuple(range(n, 2 * n))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)])
    o = bpy.data.objects.new(name, me); S.collection.objects.link(o); o.parent = bat; me.materials.append(m)
    b = o.modifiers.new('Bevel', 'BEVEL'); b.width = bevel; b.segments = 5; b.limit_method = 'ANGLE'; b.angle_limit = math.radians(50)
    for p in me.polygons: p.use_smooth = True
    o.modifiers.new('WN', 'WEIGHTED_NORMAL')
    return o

# units: 1 = 1 cm. Blade 15.2 x 15.8, centre at the origin; the handle goes down (-y).
def blade(cut, inset=0.0):
    a, b = 7.6 - inset, 7.9 - inset; pts = []
    for i in range(160):
        t = 2 * math.pi * i / 160; x, y = a * math.cos(t), b * math.sin(t)
        if y < cut: continue
        pts.append((x, y))
    return pts
def ordered(p):  # start after the cut so that the outline is one loop
    return sorted(p, key=lambda q: (math.atan2(q[1], q[0]) + math.pi / 2) % (2 * math.pi))
wood = [q for q in ordered(blade(-6.6))]
wood = [(1.75, -9.6), (2.3, -8.0)] + wood + [(-2.3, -8.0), (-1.75, -9.6)]
slab('Blade', wood, -0.35, 0.35, 0.12, WOOD)
slab('RubberFront', ordered(blade(-5.6, 0.12)), 0.36, 0.80, 0.16, RED)
slab('RubberBack', ordered(blade(-5.6, 0.12)), -0.80, -0.36, 0.16, NAVY)

def handle(y0, y1, w0, w1, z, m, bev=0.75):
    return slab('Handle', [(-w1, y1), (-w0, y0), (w0, y0), (w1, y1)], -z, z, bev, m)
handle(-15.6, -7.2, 2.15, 1.75, 1.35, NAVY)
for y, w in ((-8.9, 1.90), (-13.9, 2.12)):  # two orange bands
    handle(y - 0.55, y + 0.55, w + 0.04, w, 1.42, ORANGE, 0.25)

bat.rotation_euler = (math.radians(-14), math.radians(20), math.radians(-40))
bat.location = (0.9, 2.0, 0)
bpy.ops.mesh.primitive_uv_sphere_add(segments=96, ring_count=48, radius=3.2, location=(5.6, -7.4, 2.6))
ball = bpy.context.object; ball.name = 'Ball'; ball.data.materials.append(BALL); bpy.ops.object.shade_smooth()

cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); S.collection.objects.link(cam); S.camera = cam
cam.location = (0, 0, 90); cam.data.lens = 85; cam.data.sensor_width = 36
cam.data.clip_end = 500
def area(loc, power, sz, col=(1, 1, 1)):
    l = bpy.data.lights.new('L', 'AREA'); l.energy = power; l.size = sz; l.color = col
    o = bpy.data.objects.new('L', l); S.collection.objects.link(o); o.location = loc
    o.rotation_euler = (-o.location).to_track_quat('-Z', 'Y').to_euler()
area((-28, 34, 45), 30000, 20); area((36, -8, 32), 5500, 30, (0.75, 0.86, 1)); area((10, -38, 8), 4500, 14, (1, 0.8, 0.55))
S.world = bpy.data.worlds.new('W'); S.world.use_nodes = True
bg = next(x for x in S.world.node_tree.nodes if x.type == 'BACKGROUND'); bg.inputs[0].default_value = (0.55, 0.65, 0.85, 1); bg.inputs[1].default_value = 0.35
S.render.engine = 'CYCLES'; S.cycles.samples = 160; S.cycles.use_denoising = True
try:
    p = bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type = 'OPTIX'; p.get_devices()
    for d in p.devices: d.use = True
    S.cycles.device = 'GPU'
except Exception as e: print('CPU', e)
S.view_settings.view_transform = 'Standard'
S.render.film_transparent = True; S.render.resolution_x = S.render.resolution_y = size
S.render.image_settings.file_format = 'PNG'; S.render.image_settings.color_mode = 'RGBA'; S.render.filepath = out
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'AppIcon.blend'))
bpy.ops.render.render(write_still=True)
