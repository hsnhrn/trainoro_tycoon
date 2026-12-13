"""Measure and stage re-imported ART-014 FBXs with the baked ANIM-003 actions.

Run separately with -- --check and -- --render, using -b -noaudio -t 2 and
--python-exit-code 1. Review files are written under review/ART-014.
"""
from collections import defaultdict
import hashlib
import json
import math
from pathlib import Path
import re
import subprocess
import sys
import tempfile

import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector
from mathutils.bvhtree import BVHTree

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
REVIEW = ROOT / 'review/ART-014'
sys.path[:0] = [str(HERE), str(ROOT.parent / 'Animations/Own/scripts')]
from build_furniture import HELD_PROPS, mesh_children, qa_check, run_and_exit
# The ANIM-001 module imported by ANIM-003 parses Blender's script arguments.
script_args = sys.argv[:]
try:
    if '--' in sys.argv:
        del sys.argv[sys.argv.index('--'):]
    import build_room_anims as anim
    from build_rally_anims import box
finally:
    sys.argv[:] = script_args

# All pivots below use Blender model space. The exported JSON converts to
# the same Unity axes as the character placement in room_anims.json.
PARTS = {
    anim.BIKE: {
        'crank': ('ExerciseBike_Crank', 'ExerciseBike', (0,-.405,.398), (1,0,0)),
        'pedal_l': ('ExerciseBike_PedalL', 'ExerciseBike_Crank', (.156,-.288,.453), (1,0,0)),
        'pedal_r': ('ExerciseBike_PedalR', 'ExerciseBike_Crank', (-.156,-.522,.343), (1,0,0)),
    },
    anim.ROW: {
        'row_seat': ('Rower_Seat', 'Rower', (-.45,-.275,.412), (1,0,0)),
        'row_handle': ('Rower_Handle', 'Rower', (.676,-.275,.484), (1,0,0)),
    },
    anim.PRESS: {
        'bench_bar': ('WeightBench_Bar', 'WeightBench', (0,-.155,1.093), (0,-1,0)),
    },
    anim.RUN: {
        'belt': ('Treadmill_Belt', 'Treadmill', (0,-.857,.26), (0,1,0)),
    },
}
ANIMATIONS = json.loads(anim.USE.read_text())
BELT_REPEAT = 1.514
BELT_SPEED = .484 / (.405 * (anim.ACTIVITIES[anim.RUN].steps / anim.FPS))
# The original bike placement put one trouser vertex 22.2 mm into the saddle.
ROOT_HEIGHT_ADJUSTMENT = {anim.BIKE: .0035}


def import_model(path):
    known = set(bpy.data.objects)
    assert bpy.ops.import_scene.fbx(filepath=str(path), use_anim=False) == {'FINISHED'}
    objects = set(bpy.data.objects) - known
    roots = [obj for obj in objects if obj.parent is None]
    assert len(roots) == 1 and roots[0].name == path.stem
    root = roots[0]
    bpy.context.view_layer.update()
    assert root.matrix_world.translation.length < 1e-5
    assert len(root.children_recursive) == len(objects) - 1
    return root


def new_scene():
    bpy.ops.wm.read_homefile(use_empty=True)
    bpy.context.scene.render.fps = anim.FPS


def point_set(points):
    # FBX round trips add submicrometre rounding at localized pivots.
    return np.array([tuple(point) for point in points], dtype=np.float64)


def model_info(path):
    root = import_model(path)
    meshes = mesh_children(root)
    pairs = [(obj, [obj.matrix_world @ v.co for v in obj.data.vertices]) for obj in meshes]
    points = point_set(p for _, ps in pairs for p in ps)
    by_material = defaultdict(list)
    for obj, points_in_mesh in pairs:
        assert len(obj.data.materials) == 1 and obj.data.uv_layers
        assert all(len(p.vertices) == 3 for p in obj.data.polygons)
        by_material[obj.data.materials[0].name].extend(points_in_mesh)
    lo, hi = points.min(axis=0), points.max(axis=0)
    colours = {obj.data.materials[0].name: list(obj.data.materials[0].diffuse_color) for obj in meshes}
    info = dict(triangles=sum(len(obj.data.polygons) for obj in meshes),
                materials=sorted(by_material), material_rgba=colours,
                dimensions_blender_m=(hi-lo).tolist(), bounds_blender_m=[lo.tolist(), hi.tolist()],
                bytes=path.stat().st_size, sha256=hashlib.sha256(path.read_bytes()).hexdigest(),
                texture_count=len({node.image.name for obj in meshes for mat in obj.data.materials
                                   for node in mat.node_tree.nodes
                                   if node.type == 'TEX_IMAGE' and node.image}))
    return root, info, {mat: point_set(pts) for mat, pts in by_material.items()}


def read_parts(root, name):
    parts = {}
    for key, (node, parent, pivot, _) in PARTS[name].items():
        obj = bpy.data.objects[node]
        assert obj.type == 'EMPTY' and obj.parent.name == parent, node
        assert (obj.matrix_world.translation-Vector(pivot)).length < 1e-5, node
        assert obj.matrix_local.to_quaternion().angle < 1e-5, (node,obj.matrix_local)
        for mesh in obj.children:
            if mesh.type == 'MESH':
                material = re.sub(r'\.\d{3}$', '', mesh.data.materials[0].name)
                assert mesh.name == f'{node}_{material}', mesh.name
                assert mesh.matrix_local.translation.length < 1e-5, mesh.name
        parts[key] = obj
    assert set(parts.values()) == {obj for obj in root.children_recursive if obj.type == 'EMPTY'}
    return parts


def belt_uv(root):
    belt = next(m for m in mesh_children(root) if m.parent.name == 'Treadmill_Belt')
    layer = belt.data.uv_layers.active
    top = [p for p in belt.data.polygons if all(
        abs((belt.matrix_world @ belt.data.vertices[i].co).z-.26) < 1e-5 for i in p.vertices)]
    errors = []
    for polygon in top:
        for i in polygon.loop_indices:
            pos = belt.matrix_world @ belt.data.vertices[belt.data.loops[i].vertex_index].co
            uv = layer.data[i].uv
            errors.append(max(abs(uv.x - (pos.x/.515+.5)), abs(uv.y - ((-pos.y-.1)/BELT_REPEAT))))
    assert errors and max(errors) < 1e-5, errors
    return dict(top_triangles=len(top), max_uv_error=max(errors), metres_per_v=BELT_REPEAT)


def mechanics(name, parts, rest, blender_to_local, t):
    for key, obj in parts.items():
        if key == 'crank':
            obj.matrix_basis = rest[key] @ Matrix.Rotation(t*math.tau, 4, 'X')
        elif key.startswith('pedal_'):
            obj.matrix_basis = rest[key] @ Matrix.Rotation(-t*math.tau, 4, 'X')
        elif key in ('row_seat', 'row_handle', 'bench_bar'):
            motion = anim.mechanical_transforms(name, t)[key].translation
            travel = anim.ACTIVITIES[name].placement.to_3x3() @ motion
            obj.matrix_basis = Matrix.Translation(blender_to_local @ travel) @ rest[key]
    bpy.context.view_layer.update()


def triangles(obj, matrix):
    return [matrix @ v.co for v in obj.data.vertices], [tuple(p.vertices) for p in obj.data.polygons]


def mesh_islands(mesh, matrix, label):
    points, faces = triangles(mesh, matrix)
    neighbours = [[] for _ in points]
    for e in mesh.data.edges:
        a, b = e.vertices
        neighbours[a].append(b)
        neighbours[b].append(a)
    island_of = {}
    islands = []
    for index in range(len(points)):
        if index in island_of:
            continue
        indices = [index]
        island_of[index] = (len(islands), 0)
        for vertex in indices:
            for neighbour in neighbours[vertex]:
                if neighbour not in island_of:
                    island_of[neighbour] = (len(islands),len(indices))
                    indices.append(neighbour)
        islands.append(([points[i] for i in indices], []))
    for face in faces:
        islands[island_of[face[0]][0]][1].append(tuple(island_of[i][1] for i in face))
    for i, (vertices, polygons) in enumerate(islands):
        bounds = [[round(fn(v[k] for v in vertices), 4) for k in range(3)] for fn in (min,max)]
        yield label, mesh.name, i, vertices, polygons, bounds


def geometry_for_review(root, parts, placement):
    labels = {obj: key for key, obj in parts.items()}
    blocks = defaultdict(lambda: ([], []))
    islands = []
    for mesh in mesh_children(root):
        part = labels.get(mesh.parent, 'fixed')
        local = placement.inverted() @ mesh.matrix_world
        points, faces = triangles(mesh, local)
        vertices, polygons = blocks[part]
        polygons.extend(tuple(len(vertices)+i for i in face) for face in faces)
        vertices.extend(points)
        islands.extend(mesh_islands(mesh, local, part))
    trees = {key: BVHTree.FromPolygons(*value, all_triangles=True) for key, value in blocks.items()}
    return trees, islands


def inspect_sweep(islands, transforms):
    """Report which separated islands intersect at this frame, including hardware joints."""
    fixed, moving = [], []
    for part, mesh, index, vertices, faces, bounds in islands:
        transform = transforms.get(part)
        points = [transform @ v for v in vertices] if transform else vertices
        tree = BVHTree.FromPolygons(points, faces, all_triangles=True)
        record = (part, mesh, index, tree, bounds)
        (moving if transform else fixed).append(record)
    hits = []
    for k, (part, mesh, i, tree, bounds) in enumerate(moving):
        for other, other_mesh, j, other_tree, other_bounds in fixed + moving[:k]:
            if other != part and tree.overlap(other_tree):
                hits.append((f'{mesh}[{i}] / {other_mesh}[{j}]', (part,other,bounds,other_bounds)))
    return hits


def joint_contact(part, other, bounds, other_bounds):
    pair = {part,other}
    if pair == {'crank','fixed'} and bounds[1][0]-bounds[0][0] > .23:
        return 'Crank axle and fixed frame bearings'
    if 'crank' in pair and pair & {'pedal_l','pedal_r'}:
        return 'Pedal platform and its crank spindle'
    if pair == {'row_seat','fixed'} and other_bounds[1][1]-other_bounds[0][1] > 1.2:
        return 'Seat carriage and rail'
    return None


def check_motion(name):
    bpy.ops.wm.open_mainfile(filepath=str(anim.BLEND))
    scene = bpy.context.scene
    rig = bpy.data.objects['Member_A']
    body = next(o for o in rig.children if o.type == 'MESH')
    spec = anim.ACTIVITIES[name]
    root = import_model(spec.path)
    parts = read_parts(root, name)
    rest = {key: obj.matrix_basis.copy() for key, obj in parts.items()}
    rest_world = {key: obj.matrix_world.copy() for key, obj in parts.items()}
    blender_to_local = root.matrix_world.to_3x3().inverted()
    trees, islands = geometry_for_review(root, parts, spec.placement)
    contact_trees = dict(trees)
    if name == anim.RUN:
        contact_trees['fixed'] = trees['belt']
    groups = anim.group_arrays(body)
    anim.assign(rig, bpy.data.actions[name])
    samples, collisions = defaultdict(list), {}
    errors = []
    max_motion_delta = 0.0
    worst_overlap = dict(depth_m=0.0)
    for i in range(spec.steps*2+1):
        f = 1+i/2
        t = (f-1)/spec.steps
        scene.frame_set(int(f), subframe=f-int(f))
        mechanics(name, parts, rest, blender_to_local, t)
        expected = anim.mechanical_transforms(name,t)
        transforms = {}
        for key, obj in parts.items():
            delta = spec.placement.inverted() @ obj.matrix_world @ rest_world[key].inverted() @ spec.placement
            reference = expected.get('crank_l' if key == 'crank' else key)
            if reference is not None:
                max_motion_delta = max(max_motion_delta, max(abs(delta[i][j]-reference[i][j])
                                                              for i in range(4) for j in range(4)))
                transforms[key] = delta
        arr = anim.coords(body)
        arr[:,2] += ROOT_HEIGHT_ADJUSTMENT.get(name,0)
        for key, value in anim.support_samples(name,t,rig,arr,groups,contact_trees).items():
            samples[key].append(value)
        for key, (part,other,bounds,other_bounds) in inspect_sweep(islands,transforms):
            if key not in collisions:
                collisions[key] = dict(part=part, other_part=other, moving_bounds_clip_m=bounds,
                                       other_bounds_clip_m=other_bounds, frames=[],
                                       joint=joint_contact(part,other,bounds,other_bounds))
            collisions[key]['frames'].append(f)

        # As in ANIM-003, use nearest signed surface samples as a penetration
        # screen. Test the actual FBX node transform, every baked frame.
        for key, tree in trees.items():
            inverse = transforms[key].inverted() if key in transforms else Matrix.Identity(4)
            for vertex, pt in enumerate(arr):
                p = inverse @ Vector(pt)
                near, normal, _, dist = tree.find_nearest(p, .065)
                if dist is not None and dist > worst_overlap['depth_m'] and (p-near).dot(normal) < -.85*dist:
                    worst_overlap = dict(depth_m=dist, frame=f, part=key, body_vertex=vertex,
                                         clip_position_blender_m=pt.tolist())

    summary = {}
    for key, values in samples.items():
        valid = [x for x in values if x is not None]
        summary[key] = dict(samples=len(values), missing=len(values)-len(valid),
                            min_m=min(valid,default=None), max_m=max(valid,default=None))
        if len(valid) != len(values) or max(map(abs,valid),default=math.inf) > .020:
            errors.append(key)
    assert max_motion_delta < 1e-5, (name,max_motion_delta)
    return dict(frames=[1,spec.steps+1], samples=spec.steps*2+1, sample_spacing_frames=.5, fps=anim.FPS,
                character_height_adjustment_m=ROOT_HEIGHT_ADJUSTMENT.get(name,0),
                contacts=summary, contact_errors=errors, max_reference_matrix_delta=max_motion_delta,
                nearest_surface_penetration_screen=worst_overlap, moving_surface_overlaps=collisions,
                unexpected_machine_overlaps=[key for key, rec in collisions.items() if not rec['joint']])


def metadata_model(name):
    spec = anim.ACTIVITIES[name]
    source = next(clip for clip in ANIMATIONS['clips'] if clip['clip'] == name)
    parts = []
    for key, (node,parent,pivot,axis) in PARTS[name].items():
        parent_pivot = PARTS[name]['crank'][2] if key.startswith('pedal_') else (0,0,0)
        item = dict(node=node, parent=parent, pivot_m=anim.unity(Vector(pivot)),
                    parent_local_rest_position_m=anim.unity(Vector(pivot)-Vector(parent_pivot)),
                    axis=anim.unity(Vector(axis)))
        if key in ('crank','pedal_l','pedal_r'):
            # Lateral rotations about Blender +X conjugate to positive Unity
            # rotations about +X under the mirrored Blender-to-Unity basis.
            item['axis'] = [1,0,0]
            item['motion'] = dict(type='rotate', space='parent_local',
                                  degrees_per_cycle=360 if key == 'crank' else -360,
                                  start_degrees=0, interpolation='linear')
        elif key == 'belt':
            item['motion'] = dict(type='uv_scroll', channel=0, uv_axis='V',
                                  metres_per_uv_repeat=BELT_REPEAT, surface_speed_m_s=BELT_SPEED,
                                  texture_sample_offset_v_per_s=BELT_SPEED/BELT_REPEAT,
                                  offset='Add rate times continuous elapsed running seconds to V. Repeat wrap. Stop when idle.',
                                  surface_direction_model=[0,0,-1])
        else:
            samples = source['preview_part_clip_space_unity_transforms'][key]
            model_direction = spec.placement.to_3x3()
            track = []
            for sample in samples:
                x,y,z = sample['translation']
                delta = model_direction @ Vector((-x,-z,y))
                track.append(dict(time_s=sample['time_s'], translation_m=anim.unity(delta)))
            item['motion'] = dict(type='translate', space='furniture_model', interpolation='linear',
                                  idle_translation_m=[0,0,0], samples=track)
            if key == 'row_handle':
                item['axis'] = None
                item['translation_plane_axes'] = [[-1,0,0],[0,1,0]]
            elif key == 'bench_bar':
                item['axis'] = None
                item['translation_plane_axes'] = [[0,0,-1],[0,1,0]]
        parts.append(item)
    position = list(source['position'])
    position[1] += ROOT_HEIGHT_ADJUSTMENT.get(name,0)
    return dict(model=spec.furniture, clip=name, duration_s=source['duration_s'],
                loop=source['loop'], character_position_m=position, character_yaw_deg=source['yaw'],
                character_height_adjustment_m=ROOT_HEIGHT_ADJUSTMENT.get(name,0), parts=parts)


def check_held_prop(model, name):
    bpy.ops.wm.open_mainfile(filepath=str(anim.BLEND))
    rig = bpy.data.objects['Member_A']
    body = next(obj for obj in rig.children if obj.type == 'MESH')
    root = import_model(ROOT/'export'/f'{model}.fbx')
    grip_name = 'Cup_CupTeal' if model == 'Cup' else 'Dumbbell_DumbbellSteel'
    grip = bpy.data.objects[grip_name]
    assert grip.parent == root
    tree = BVHTree.FromPolygons(*triangles(grip,grip.matrix_world), all_triangles=True)
    groups = anim.group_arrays(body)
    duration = anim.ACTIVITIES[name].steps
    metadata = next(clip['held_props'] for clip in ANIMATIONS['clips'] if clip['clip'] == name)
    contacts = defaultdict(list)
    anim.assign(rig,bpy.data.actions[name])
    for frame in range(1,duration+2):
        t = (frame-1)/duration
        if model == 'Cup' and not .32 < t < .61:
            continue
        bpy.context.scene.frame_set(frame)
        vertices = anim.coords(body)
        for key, entry in metadata.items():
            bone = rig.pose.bones[entry['bone']]
            centre = bone.matrix @ Vector(entry['offset_blender_bone_local_m'])
            if model == 'Cup':
                expected, rotation = anim.cup_pose(t,rig)
                assert (centre-expected).length < 1e-5, (frame, centre, expected)
            else:
                rotation = bone.matrix.to_quaternion() @ Quaternion(entry['rotation_blender_bone_local_wxyz'])
            placement = Matrix.Translation(centre) @ rotation.to_matrix().to_4x4()
            contacts[key].append(anim.near_component(tree, vertices[groups[entry['bone']]], placement))
    return {hand: dict(samples=len(gaps), max_gap_to_grip_m=max(gaps)) for hand,gaps in contacts.items()}


def check():
    report = dict(profile='game', models={}, clips={})
    for name, spec in [(clip,anim.ACTIVITIES[clip]) for clip in PARTS] + [(n,None) for n in HELD_PROPS]:
        model = spec.furniture if spec else name
        path = spec.path if spec else ROOT/'export'/f'{model}.fbx'
        new_scene()
        row = report['models'][model] = {}
        if spec:
            _, row['before'], before_points = model_info(REVIEW/'before'/path.name)
            new_scene()
        root, row['after'], after_points = model_info(path)
        qa = row['game_qa'] = qa_check.run(objects=[o.name for o in mesh_children(root)], profile='game')
        assert qa['pass'], (model,qa['errors'])
        assert all(not obj['boundary_edges'] and not obj['nonmanifold_edges'] for obj in qa['objects'].values())
        if spec:
            read_parts(root,name)
            delta = {}
            assert set(before_points) == set(after_points)
            # Directional nearest-vertex distances with identical material grouping.
            from mathutils.kdtree import KDTree
            for material, a in before_points.items():
                b = after_points[material]
                both = []
                for src,dst in ((a,b),(b,a)):
                    tree = KDTree(len(dst))
                    for i,p in enumerate(dst):
                        tree.insert(Vector(p),i)
                    tree.balance()
                    both.append(max(tree.find(Vector(p))[2] for p in src))
                delta[material] = max(both)
            row['rest_geometry_max_vertex_delta_by_material_m'] = delta
            assert max(delta.values()) < 1e-5 and row['after']['material_rgba'] == row['before']['material_rgba']
            assert row['after']['triangles'] <= row['before']['triangles'] * 1.10
            if name == anim.RUN:
                row['belt_uv'] = belt_uv(root)
        else:
            assert row['after']['triangles'] <= HELD_PROPS[name][1] and row['after']['texture_count'] == 0
            assert max(abs(a+b) for a,b in zip(*row['after']['bounds_blender_m'])) < 1e-5
        print('MODEL',model,row['after']['triangles'],row['after']['dimensions_blender_m'],
              qa['errors'],flush=True)
    for name in PARTS:
        report['clips'][name] = check_motion(name)
        data = report['clips'][name]
        print('MOTION',name,data['contact_errors'],data['nearest_surface_penetration_screen'],
              data['unexpected_machine_overlaps'],flush=True)
    report['held_prop_contacts'] = {model: check_held_prop(model,name)
                                    for model,name in [('Cup',anim.CAFE),('Dumbbell',anim.DUMB)]}
    write_json(REVIEW/'qa.json', report)
    metadata = dict(coordinate_system='Unity X right, Y up, Z forward. Metres and degrees, relative to furniture pivot.',
                    reference='ArtSource/Animations/Own/export/room_anims.json',
                    positions='pivot_m and motion axes are in furniture axes. Use parent_local_rest_position_m for hierarchy.',
                    models=[metadata_model(name) for name in PARTS],
                    held_props={clip['clip']: clip['held_props'] for clip in ANIMATIONS['clips']
                                if 'held_props' in clip})
    write_json(ROOT/'export/moving_parts.json', metadata)
    assert all(not clip['contact_errors'] and not clip['unexpected_machine_overlaps']
               and clip['nearest_surface_penetration_screen']['depth_m'] <= .020
               for clip in report['clips'].values())
    assert all(hand['max_gap_to_grip_m'] <= .020 for model in report['held_prop_contacts'].values()
               for hand in model.values())


def write_json(path, data):
    path.write_text(json.dumps(data, indent=2)+'\n')


def render_still(path):
    bpy.context.scene.render.filepath = str(path)
    bpy.ops.render.render(write_still=True)


def render_rest():
    summary = {}
    for name in PARTS:
        spec = anim.ACTIVITIES[name]
        paths = [REVIEW/'before'/spec.path.name,spec.path]
        with tempfile.TemporaryDirectory(dir=REVIEW, prefix='rest-') as tmp:
            directory = Path(tmp)
            for column, path in enumerate(paths):
                new_scene()
                root = import_model(path)
                camera = anim.review_camera(440,360)
                bpy.context.scene.display.shading.color_type = 'MATERIAL'
                points = [obj.matrix_world @ v.co for obj in mesh_children(root) for v in obj.data.vertices]
                for row, axis in enumerate(((2,-3,1.9),(-2,1.4,1.5))):
                    orientation = (-Vector(axis)).to_track_quat('-Z','Y')
                    projected = [orientation.inverted() @ pt for pt in points]
                    lo,hi = [Vector([fn(v[k] for v in projected) for k in range(3)]) for fn in (min,max)]
                    centre = orientation @ ((lo+hi)*.5)
                    scale = max((hi-lo).x, (hi-lo).y*440/360)*1.12
                    anim.camera_view(camera,centre+Vector(axis),centre,scale)
                    render_still(directory/f'{row}_{column}.png')
            result = subprocess.check_output(['python3','-c', '''
from pathlib import Path
from PIL import Image, ImageChops, ImageDraw, ImageFont
import json, sys
directory, output = map(Path, sys.argv[1:])
canvas = Image.new("RGB",(880,750),(25,31,37))
draw = ImageDraw.Draw(canvas)
font = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",16)
draw.text((14,6), "Before", font=font, fill="white")
draw.text((454,6), "After", font=font, fill="white")
metrics = []
for row in range(2):
    a,b = [Image.open(directory/f"{row}_{col}.png").convert("RGB") for col in range(2)]
    canvas.paste(a,(0,30+row*360))
    canvas.paste(b,(440,30+row*360))
    diff = ImageChops.difference(a,b)
    histogram = diff.convert("L").histogram()
    metrics.append(dict(changed_luminance_pixels=sum(histogram[1:]), levels_over_8=sum(histogram[9:]),
                        pixels=a.width*a.height, maximum_rgb_channel_delta=max(v[1] for v in diff.getextrema())))
canvas.save(output)
print(json.dumps(metrics))
''', str(directory), str(REVIEW/f'{spec.furniture}_rest.png')], text=True)
            summary[spec.furniture] = json.loads(result)
    return summary


VIEWS = {
    anim.BIKE: {'front':((.92,-4.0,2.13),(0,-.07,.79),2.13),
                'side':((4.14,-.16,1.61),(0,-.08,.79),2.16)},
    anim.ROW: {'front':((1.0,-4.0,2.18),(0,-.24,.67),2.31),
               'side':((4.15,-.34,1.63),(0,-.33,.67),2.70)},
    anim.PRESS: {'front':((.25,-3.6,2.1),(0,.14,.62),2.29),
                 'side':((3.7,-.6,1.54),(0,.07,.63),2.35)},
    anim.RUN: {'front':((1.22,-4.0,2.50),(0,-.11,.94),2.53),
               'side':((4.3,-.13,1.89),(0,-.17,1.01),2.38)},
}


def belt_markers(belt):
    """Review-only UV marker texture to make the scroll visible in Workbench."""
    mat = belt.data.materials[0].copy()
    belt.data.materials[0] = mat
    image = bpy.data.images.new('Review belt markers', width=8, height=256)
    pixels = []
    for y in range(256):
        for x in range(8):
            shade = (.42,.49,.5) if y % 32 < 5 else (.10,.13,.14)
            pixels.extend((*shade,1))
    image.pixels = pixels
    image.update()
    tex = mat.node_tree.nodes.new('ShaderNodeTexImage')
    tex.image = image
    mat.node_tree.nodes.active = tex
    layer = belt.data.uv_layers.active
    return layer, [loop.uv.y for loop in layer.data]


def render_motion():
    # Keep temporary frame PNGs in the task's ignored review folder.
    tempfile.tempdir = str(REVIEW)
    for name, views in VIEWS.items():
        bpy.ops.wm.open_mainfile(filepath=str(anim.BLEND))
        rig = bpy.data.objects['Member_A']
        scene = bpy.context.scene
        camera = anim.review_camera(232,250)
        scene.world.color = (.23,.255,.28)
        box('Studio floor',(0,0,-.034),(40,40,.066),(.25,.283,.305))
        spec = anim.ACTIVITIES[name]
        root = import_model(spec.path)
        parts = read_parts(root,name)
        rest = {key: obj.matrix_basis.copy() for key,obj in parts.items()}
        blender_to_local = root.matrix_world.to_3x3().inverted()
        root.matrix_world = spec.placement.inverted() @ root.matrix_world
        rig.matrix_world = Matrix.Translation((0,0,ROOT_HEIGHT_ADJUSTMENT.get(name,0))) @ rig.matrix_world
        anim.assign(rig,bpy.data.actions[name])
        if name == anim.RUN:
            belt = next(m for m in mesh_children(root) if m.parent == parts['belt'])
            layer, v_rest = belt_markers(belt)

        def stage(view, frame):
            mechanics(name,parts,rest,blender_to_local,(frame-1)/spec.steps)
            if name == anim.RUN:
                offset = BELT_SPEED * (frame-1) / anim.FPS / BELT_REPEAT
                for loop, v in zip(layer.data,v_rest):
                    loop.uv.y = v+offset
            anim.camera_view(camera,*views[view])

        frames = [1+round(spec.steps*i/7) for i in range(8)]
        anim.sheet(REVIEW,name,frames,list(views),stage)


def render():
    rests = render_rest()
    render_motion()
    path = REVIEW/'qa.json'
    if path.exists():
        report = json.loads(path.read_text())
        report['rest_render_comparisons'] = rests
        write_json(path,report)
    print('REST IMAGES',rests,flush=True)


def main():
    if '--check' in sys.argv:
        check()
    if '--render' in sys.argv:
        render()


if __name__ == '__main__':
    run_and_exit(main)
