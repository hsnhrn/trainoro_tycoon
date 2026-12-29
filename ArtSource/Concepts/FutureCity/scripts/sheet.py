"""A contact sheet: every model twice (front and back quarter) on a plain ground."""
import bpy, math
from mathutils import Vector
def bounds(root):
    P = [o.matrix_world @ Vector(c) for o in root.children for c in o.bound_box]; return Vector([min(p[i] for p in P) for i in range(3)]), Vector([max(p[i] for p in P) for i in range(3)])
def sheet(roots, path, per=5, size=(1900, 1250), views=(0,), scale=None):
    bpy.context.view_layer.update(); sc = bpy.context.scene; n = len(roots); rows = math.ceil(n / per); big = 5.2
    for i, r in enumerate(roots):
        lo, hi = bounds(r); k = min(1.6, 4.3 / max(hi - lo)); r.scale = (k, k, k); r.rotation_euler.z = math.radians(-38); r.location = ((i % per) * big, (i // per) * -big * 1.25, 0)
    sc.render.engine = 'CYCLES'; sc.cycles.samples = 40; sc.cycles.use_denoising = True
    try:
        p = bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type = 'OPTIX'; p.get_devices(); [setattr(d, 'use', True) for d in p.devices]; sc.cycles.device = 'GPU'
    except Exception as e: print('CPU', e)
    w = bpy.data.worlds.new('W'); sc.world = w; w.use_nodes = True; b = next(x for x in w.node_tree.nodes if x.type == 'BACKGROUND'); b.inputs[0].default_value = (.62, .72, .85, 1); b.inputs[1].default_value = .9
    s = bpy.data.objects.new('S', bpy.data.lights.new('S', 'SUN')); s.data.energy = 3.5; s.data.angle = .02; s.rotation_euler = (math.radians(42), 0, math.radians(35)); sc.collection.objects.link(s)
    me = bpy.data.meshes.new('G'); me.from_pydata([(-200, -200, 0), (200, -200, 0), (200, 200, 0), (-200, 200, 0)], [], [(0, 1, 2, 3)]); g = bpy.data.objects.new('G', me); sc.collection.objects.link(g); m = bpy.data.materials.new('G'); m.use_nodes = True; next(x for x in m.node_tree.nodes if x.type == 'BSDF_PRINCIPLED').inputs[0].default_value = (.35, .36, .38, 1); me.materials.append(m)
    c = bpy.data.objects.new('C', bpy.data.cameras.new('C')); sc.collection.objects.link(c); sc.camera = c; c.data.type = 'ORTHO'; W = per * big; mid = Vector(((per - 1) * big / 2, -(rows - 1) * big * 1.25 / 2, 1.3)); d = Vector((0, -1, .62)).normalized(); c.location = mid + d * 80; c.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); c.data.ortho_scale = W * 1.02; c.data.clip_end = 300
    sc.render.resolution_x, sc.render.resolution_y = size[0], int(size[0] * (rows * big * 1.25 * .60 + 2.2) / W); sc.render.filepath = path; sc.view_settings.view_transform = 'AgX'; sc.view_settings.look = 'AgX - Medium High Contrast'; bpy.ops.render.render(write_still=True)
