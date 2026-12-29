"""CITY-001: poses the game's own people (read only) and keeps them as plain meshes in work/people.blend."""
import bpy, math, os
from mathutils import Matrix, Vector, Quaternion
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.join(HERE, '../../..'); OUT = os.path.join(HERE, '../work/people.blend')
bpy.ops.wm.read_factory_settings(use_empty=True)
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))
def turn(rig, bone, axis, deg):
    """Turns a bone about a world axis through its head."""
    p = rig.pose.bones.get(bone)
    if not p: print('no bone', bone); return
    bpy.context.view_layer.update(); m = p.matrix.copy(); h = m.translation.copy()
    p.matrix = Matrix.Translation(h) @ Matrix.Rotation(math.radians(deg), 4, axis) @ Matrix.Translation(-h) @ m; bpy.context.view_layer.update()
# the people look along -Y; + about X tips the lower end of a hanging limb forward (-Y)... checked in the picture
def arms_down(r, a=36): turn(r, 'upperarm_l', Y, a); turn(r, 'upperarm_r', Y, -a)
def stand(r): arms_down(r); turn(r, 'lowerarm_l', X, -14); turn(r, 'lowerarm_r', X, -20)
def walk(r):
    arms_down(r); turn(r, 'thigh_l', X, -26); turn(r, 'calf_l', X, 14); turn(r, 'thigh_r', X, 18); turn(r, 'calf_r', X, 24)
    turn(r, 'upperarm_r', X, -24); turn(r, 'lowerarm_r', X, -28); turn(r, 'upperarm_l', X, 22); turn(r, 'lowerarm_l', X, -14)
def play(r):
    arms_down(r, 20); turn(r, 'pelvis', X, 14); turn(r, 'thigh_l', X, -44); turn(r, 'thigh_r', X, -44); turn(r, 'calf_l', X, 46); turn(r, 'calf_r', X, 46)
    turn(r, 'thigh_l', Y, -12); turn(r, 'thigh_r', Y, 12); turn(r, 'foot_l', X, -14); turn(r, 'foot_r', X, -14)
    turn(r, 'upperarm_r', X, -38); turn(r, 'lowerarm_r', X, -55); turn(r, 'upperarm_l', X, -30); turn(r, 'lowerarm_l', X, -60)
def sit(r):
    arms_down(r, 34); turn(r, 'thigh_l', X, -82); turn(r, 'thigh_r', X, -82); turn(r, 'calf_l', X, 80); turn(r, 'calf_r', X, 80)
    turn(r, 'upperarm_r', X, -28); turn(r, 'lowerarm_r', X, -45); turn(r, 'upperarm_l', X, -28); turn(r, 'lowerarm_l', X, -45)
WHO = [('Member_A_v2', 'Street'), ('Member_B', 'Street'), ('Member_C', 'Street'), ('Member_D', 'Street'), ('Member_E', 'Street'),
       ('Member_A_v2', 'Sport1'), ('Member_B', 'Sport2'), ('Member_C', 'Sport1'), ('Member_D', 'Sport2'), ('Member_E', 'Sport3')]
n = 0
for who, outfit in WHO:
    for pose in ((stand, walk, sit) if outfit == 'Street' else (play, stand)):
        with bpy.data.libraries.load(f'{ROOT}/Characters/{who}.blend', link=False) as (a, b): b.objects = list(a.objects)
        objs = [o for o in b.objects if o]; rig = next(o for o in objs if o.type == 'ARMATURE')
        for o in objs: bpy.context.scene.collection.objects.link(o); o.hide_viewport = o.hide_render = False; o.hide_set(False)
        if n == 0: print('BONES', [p.name for p in rig.pose.bones][:70])
        keep = [o for o in objs if o.type == 'MESH' and ('Outfit' not in o.name or f'Outfit_{outfit}' in o.name)]
        print(who, outfit, [m.name for o in keep for m in o.data.materials if m]) if pose is stand else None
        pose(rig); bpy.context.view_layer.update(); dg = bpy.context.evaluated_depsgraph_get(); parts = []
        for o in keep:
            e = o.evaluated_get(dg); me = bpy.data.meshes.new_from_object(e); me.transform(o.matrix_world); q = bpy.data.objects.new('x', me); bpy.context.scene.collection.objects.link(q); parts.append(q)
        for o in objs: bpy.data.objects.remove(o)
        bpy.ops.object.select_all(action='DESELECT')
        for q in parts: q.select_set(True)
        bpy.context.view_layer.objects.active = parts[0]; bpy.ops.object.join(); q = bpy.context.object; q.name = q.data.name = f'P_{who[7]}_{outfit}_{pose.__name__}'
        lo = min(v.co.z for v in q.data.vertices); q.data.transform(Matrix.Translation((0, 0, -lo))); q.location.x = n * 1.1; n += 1
bpy.data.orphans_purge(do_recursive=True)
for m in bpy.data.materials: # sports kits are white in the file (the game tints them): tint by object colour
    if 'Outfit' in m.name or 'Sport' in m.name:
        nt = m.node_tree; b = next((x for x in nt.nodes if x.type == 'BSDF_PRINCIPLED'), None)
        if not b or not b.inputs['Base Color'].links: continue
        src = b.inputs['Base Color'].links[0].from_socket; mix = nt.nodes.new('ShaderNodeMix'); mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'; info = nt.nodes.new('ShaderNodeObjectInfo')
        mix.inputs[0].default_value = 1; nt.links.new(src, mix.inputs[6]); nt.links.new(info.outputs['Color'], mix.inputs[7]); nt.links.new(mix.outputs[2], b.inputs['Base Color'])
bpy.ops.file.make_paths_absolute(); bpy.ops.wm.save_as_mainfile(filepath=OUT)
sc = bpy.context.scene; cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'; cam.data.ortho_scale = n * 1.1 + 1
cam.location = (n * .55 - .5, -20, 5); cam.rotation_euler = (math.radians(77), 0, 0)
l = bpy.data.objects.new('l', bpy.data.lights.new('l', 'SUN')); l.data.energy = 4; l.rotation_euler = (.7, .3, 0); sc.collection.objects.link(l)
w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; next(x for x in w.node_tree.nodes if x.type == 'BACKGROUND').inputs[0].default_value = (.6, .7, .8, 1)
sc.render.engine = 'BLENDER_EEVEE'; sc.render.resolution_x = 2400; sc.render.resolution_y = 260
for i, o in enumerate(o for o in bpy.data.objects if 'Sport' in o.name): o.color = [(1, .4, .05, 1), (.1, .4, .95, 1), (.05, .7, .7, 1)][i % 3]
sc.render.filepath = os.path.join(HERE, '../work/people.png'); bpy.ops.render.render(write_still=True)
