"""3D title layer, 1 unit = 1 dp of Android's 108 dp icon. blender -b -P build_title.py -- still|anim|parts OUT SIZE SAMPLES (anim: OUT = folder, 72 frames, 24 fps; parts: OUT = folder, one picture per word / big letter for the start screen, packed by pack_title_parts.py)"""
import bpy, sys, math, os
mode, out, size, samples = sys.argv[sys.argv.index('--') + 1:]; here = os.path.dirname(os.path.abspath(__file__))
bpy.ops.wm.read_factory_settings(use_empty=True); S = bpy.context.scene
font = bpy.data.fonts.load(os.path.abspath(os.path.join(here, '../../../Assets/Trainoro/Fonts/NotoSans/NotoSans-Bold.ttf')))
def mat(n, rgb, rough=.35, coat=.4, glow=0, top=None, z0=0, z1=1):
    m = bpy.data.materials.new(n); m.use_nodes = True; N = m.node_tree.nodes; L = m.node_tree.links; b = next(x for x in N if x.type == 'BSDF_PRINCIPLED')
    b.inputs['Base Color'].default_value = (*rgb, 1); b.inputs['Roughness'].default_value = rough; b.inputs['Coat Weight'].default_value = coat
    b.inputs['Emission Color'].default_value = (*rgb, 1); b.inputs['Emission Strength'].default_value = glow
    if top:  # yellow at the top, orange at the bottom
        t = N.new('ShaderNodeTexCoord'); s = N.new('ShaderNodeSeparateXYZ'); r = N.new('ShaderNodeMapRange'); c = N.new('ShaderNodeValToRGB')
        r.inputs['From Min'].default_value = z0; r.inputs['From Max'].default_value = z1; c.color_ramp.elements[0].color = (*rgb, 1); c.color_ramp.elements[1].color = (*top, 1)
        L.new(t.outputs['Object'], s.inputs[0]); L.new(s.outputs['Y'], r.inputs['Value']); L.new(r.outputs[0], c.inputs[0]); L.new(c.outputs[0], b.inputs['Base Color']); L.new(c.outputs[0], b.inputs['Emission Color'])
    return m
NAVY = mat('Navy', (.006, .02, .10), .5, .2); WHITE = mat('White', (1, 1, 1), glow=.25); SIDE = mat('Side', (.62, .10, .005)); GREY = mat('Grey', (.45, .55, .75))
GOLD = mat('Gold', (1, .25, .005), glow=.22, top=(1, .74, .04), z0=.05, z1=.70)
def letter(ch, sz, x, y, rot, face, side, bold, edge, depth):
    root = bpy.data.objects.new('L_' + ch, None); S.collection.objects.link(root); root.location = (x, y, 0); root.rotation_euler = (math.radians(-8), 0, rot)
    for off, z, ext, ms, bev in ((bold, 0, depth, (face, side), .035), (bold + edge, -depth - .05, depth * .6, (NAVY,), .02)):
        c = bpy.data.curves.new(ch, 'FONT'); c.body = ch; c.font = font; c.size = 1; c.align_x = 'CENTER'; c.offset = off; c.extrude = ext; c.bevel_depth = bev; c.bevel_resolution = 4; c.resolution_u = 24
        for m in ms: c.materials.append(m)
        o = bpy.data.objects.new(ch, c); S.collection.objects.link(o); o.parent = root; o.location = (0, -.357, z); o.scale = (1, 1, 1)
        if len(ms) == 2:  # sides darker than the face
            bpy.context.view_layer.update(); me = bpy.data.meshes.new_from_object(o); n = bpy.data.objects.new(ch, me); S.collection.objects.link(n); n.parent = root; n.location = o.location
            for p in me.polygons: p.material_index = 0 if p.normal.z > .55 else 1
            bpy.data.objects.remove(o)
    root.scale = (sz,) * 3; return root
def width(ch): c = bpy.data.curves.new('w', 'FONT'); c.body = ch; c.font = font; o = bpy.data.objects.new('w', c); S.collection.objects.link(o); bpy.context.view_layer.update(); w = o.dimensions.x; bpy.data.objects.remove(o); return w
def line(word, sz, y, R, gap, *a):  # letters on a wide arch (radius R)
    ws = [(.28 if ch == ' ' else width(ch)) * sz for ch in word]; tot = sum(ws) + gap * (len(word) - 1); x = -tot / 2; res = []
    for ch, w in zip(word, ws):
        cx = x + w / 2; x += w + gap; th = cx / R
        if ch != ' ': res.append(letter(ch, sz, R * math.sin(th), y - R * (1 - math.cos(th)), -th, *a))
    print('LINE', word, round(tot, 1)); return res
small = line('TABLE TENNIS', 7.4, 26.0, 60, .95, WHITE, GREY, .006, .085, .10)
big = line('TYCOON', 16.2, 15.6, 110, 1.15, GOLD, SIDE, .022, .05, .12)
cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); S.collection.objects.link(cam); S.camera = cam; cam.location = (0, 0, 100); cam.data.type = 'ORTHO'; cam.data.ortho_scale = 108
for loc, e, sz, rgb in (((-40, 70, 70), 60000, 40, (1, 1, 1)), ((50, 10, 60), 16000, 40, (.8, .88, 1))):
    from mathutils import Vector
    l = bpy.data.lights.new('L', 'AREA'); l.energy = e; l.size = sz; l.color = rgb; o = bpy.data.objects.new('L', l); S.collection.objects.link(o); o.location = loc; o.rotation_euler = (Vector((0, 18, 0)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
S.world = bpy.data.worlds.new('W'); S.world.use_nodes = True; b = next(x for x in S.world.node_tree.nodes if x.type == 'BACKGROUND'); b.inputs[0].default_value = (.7, .8, 1, 1); b.inputs[1].default_value = .5
S.render.engine = 'CYCLES'; S.cycles.samples = int(samples); S.cycles.use_denoising = True; S.render.film_transparent = True; S.view_settings.view_transform = 'Standard'
try:
    p = bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type = 'OPTIX'; p.get_devices()
    for d in p.devices: d.use = True
    S.cycles.device = 'GPU'
except Exception as e: print('CPU', e)
S.render.resolution_x = S.render.resolution_y = int(size); S.render.resolution_percentage = 100; S.render.image_settings.file_format = 'PNG'; S.render.image_settings.color_mode = 'RGBA'; S.render.filepath = out
if mode == 'anim':  # letters drop in one by one and bounce, then a wave runs through TYCOON; 3 seconds
    S.render.fps = 24; S.frame_start, S.frame_end = 1, 72; S.render.use_persistent_data = True; S.render.filepath = os.path.join(out, 't_')
    for i, o in enumerate(small):
        s = o.scale.x
        for f, k in ((1, .001), (3 + i, .001), (7 + i, 1.25), (10 + i, 1), (68, 1), (72, .001)): o.scale = (s * k,) * 3; o.keyframe_insert('scale', frame=f)
    for i, o in enumerate(big):
        s, y, r = o.scale.x, o.location.y, o.rotation_euler.z; a = 12 + i * 3
        for f, dy, sx, sy in ((1, 45, 1, 1), (a, 45, .9, 1.15), (a + 6, -1.2, 1.18, .78), (a + 9, 3.2, .94, 1.08), (a + 12, 0, 1.05, .95), (a + 14, 0, 1, 1), (44 + i * 2, 0, 1, 1), (47 + i * 2, 3.4, 1.03, 1.05), (50 + i * 2, 0, 1, 1), (68, 0, 1, 1), (72, 45, 1, 1)):
            o.location.y = y + dy; o.keyframe_insert('location', frame=f); o.scale = (s * sx, s * sy, s); o.keyframe_insert('scale', frame=f)
    bpy.ops.render.render(animation=True)
elif mode == 'parts':
    parts = [('table', small[:5]), ('tennis', small[5:])] + [('big%d' % i, [o]) for i, o in enumerate(big)]
    for name, keep in parts:
        for r in small + big:
            for c in r.children: c.hide_render = r not in keep
        S.render.filepath = os.path.join(out, name + '.png'); bpy.ops.render.render(write_still=True)
else: bpy.ops.render.render(write_still=True)
