"""ART-004 original table-end robot; metres, table surface/pivot at (0,0,0).

Run with the project's Blender (no factory startup):
  blender -b -noaudio --threads 2 --python-exit-code 1 -P build_robot.py
  blender -b -noaudio --threads 2 --python-exit-code 1 -P build_robot.py -- --verify-export
All outputs are relative to this script's Equipment directory. Uses kit.py unchanged.
Only the robot is exported/saved. Table and camera are temporary review staging.
Exits explicitly after all files close: this environment can hang in PulseAudio teardown.
"""
import json
import math
import os
import sys
from pathlib import Path

import bpy
import bmesh
from mathutils import Matrix, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
from kit import Builder, MATS

BASE = Path(__file__).resolve().parents[1]
REVIEW = BASE / 'review' / 'art004'
HELPERS = Path('/home/hsn548/.claude/plugins/cache/blender-agent-skills/blender-agent-skills/1.1.0/skills/blender-asset-qa/scripts')
SPEC = dict(hopper_diameter_m=0.276, height_above_table_m=0.450,
            ball_diameter_m=0.04, visible_balls=19, nozzle_down_degrees=10,
            table_thickness_m=0.025, triangle_limit=3000)


def bevel_box(builder, mat, center, size, bevel=0.004):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1, matrix=Matrix.Diagonal((*size, 1)))
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=1, affect='EDGES')
    bmesh.ops.translate(bm, verts=list(bm.verts), vec=Vector(center))
    builder.add_bm(mat, bm)
    bm.free()


def lathe(builder, mat, profile, center, segments=20, direction=(0, 0, 1)):
    """Closed annular section, profile is ordered (radius, axial distance)."""
    bm = bmesh.new()
    rotation = Vector((0, 0, 1)).rotation_difference(Vector(direction).normalized())
    rings = []
    for radius, distance in profile:
        rings.append([bm.verts.new(Vector(center) + rotation @ Vector((
            radius * math.cos(i * math.tau / segments),
            radius * math.sin(i * math.tau / segments), distance))) for i in range(segments)])
    for j in range(len(rings)):
        for i in range(segments):
            k = (i + 1) % segments
            bm.faces.new((rings[j][i], rings[j][k], rings[(j + 1) % len(rings)][k], rings[(j + 1) % len(rings)][i]))
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    builder.add_bm(mat, bm)
    bm.free()


def build():
    # Clear the startup scene without loading factory preferences.
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    bpy.context.scene.unit_settings.system = 'METRIC'
    bpy.context.scene.unit_settings.scale_length = 1
    MATS['Ball'] = (0.98, 0.98, 0.96, 1)  # white robot balls; shared Unity Ball is orange
    b = Builder()

    # C bracket: table occupies X<=0, Z=-.025..0. Upper rubber rests on Z=0.
    # Lower jaw and pressure pad reach under the table on the nozzle (-X) side.
    b.box('Rubber', (-0.051, 0, 0.003), (0.100, 0.085, 0.006))
    bevel_box(b, 'Metal', (-0.040, 0, 0.012), (0.120, 0.091, 0.016), 0.002)
    b.box('Metal', (0.013, 0, -0.017), (0.018, 0.070, 0.063))
    b.box('Metal', (-0.032, 0, -0.047), (0.098, 0.066, 0.012))
    b.cyl('Metal', (-0.060, 0, -0.039), 0.006, 0.034, segments=8)
    b.cyl('Rubber', (-0.060, 0, -0.028), 0.023, 0.006, segments=12)
    b.cyl('Rubber', (-0.060, 0, -0.059), 0.022, 0.012, segments=10)
    b.box('Rubber', (-0.060, 0, -0.059), (0.063, 0.014, 0.008))

    # Short upright and yaw bearing feed into the head; all assemblies intersect.
    bevel_box(b, 'Rubber', (-0.073, 0, 0.096), (0.064, 0.078, 0.158))
    b.cyl('Metal', (-0.073, 0, 0.170), 0.048, 0.024, segments=12)
    bevel_box(b, 'Rubber', (-0.151, 0, 0.220), (0.165, 0.128, 0.110), 0.012)
    for sign in (-1, 1):
        bevel_box(b, 'White', (-0.144, sign * 0.063, 0.223), (0.120, 0.016, 0.072), 0.005)
        b.cyl('Metal', (-0.174, sign * 0.072, 0.222), 0.018, 0.008, axis='Y', segments=10)
        b.cyl('Rubber', (-0.174, sign * 0.076, 0.222), 0.007, 0.006, axis='Y', segments=8)
    # Three raised ventilation ribs on each cheek, firmly embedded in the shell.
    for i in range(3):
        for sign in (-1, 1):
            b.box('Rubber', (-0.119 + i * 0.012, sign * 0.071, 0.226), (0.004, 0.004, 0.034))

    angle = math.radians(SPEC['nozzle_down_degrees'])
    direction = (-math.cos(angle), 0, -math.sin(angle))
    # Actual hollow bore, closed annular solid, no black disk painted over a tube.
    lathe(b, 'Rubber', [(0.034, 0), (0.032, 0.055), (0.025, 0.055), (0.025, 0)],
          (-0.218, 0, 0.222), segments=16, direction=direction)
    lathe(b, 'Metal', [(0.036, 0.041), (0.036, 0.048), (0.028, 0.048), (0.028, 0.041)],
          (-0.218, 0, 0.222), segments=16, direction=direction)

    # Opaque tapered hopper: continuous bowl with wall, lip and recessed fill floor.
    # The upper balls sit in the fill floor (a representation of the hidden pile).
    lathe(b, 'Rubber', [(0.046, 0.266), (0.062, 0.300), (0.133, 0.414),
          (0.133, 0.421), (0.124, 0.421), (0.052, 0.300)], (-0.138, 0, 0), segments=20)
    lathe(b, 'White', [(0.138, 0.416), (0.138, 0.428), (0.120, 0.428), (0.120, 0.416)],
          (-0.138, 0, 0), segments=20)
    b.cyl('Rubber', (-0.138, 0, 0.409), 0.127, 0.010, segments=20)
    # Close-packed visible top layer, 40 mm balls, all supported by the pile surface.
    positions = [(0, 0)]
    for count, radius, phase in [(6, 0.043, 0), (12, 0.086, math.pi / 12)]:
        positions.extend((radius * math.cos(i * math.tau / count + phase),
                          radius * math.sin(i * math.tau / count + phase)) for i in range(count))
    for x, y in positions:
        b.sphere('Ball', (-0.138 + x, y, 0.430), 0.020, subdiv=2)

    # Triangulate once, so the authored and exported counts are identical.
    for bm in b.bms.values():
        if bm.faces:
            bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
            bmesh.ops.triangulate(bm, faces=list(bm.faces))
    root, parts = b.finish('BallRobot')
    root['spec_json'] = json.dumps(SPEC)
    root['pivot'] = 'Table end edge, tabletop plane; table extends toward -X'
    root['nozzle_axis'] = '-X, pitched 10 degrees down'
    for ob in parts:
        mat = ob.data.materials[0]
        mat.diffuse_color = MATS[mat.name]
        if mat.name == 'Ball':
            for polygon in ob.data.polygons:
                polygon.use_smooth = True
    # Give this small standalone asset unique UVs rather than the kit's stacked box UVs.
    bpy.ops.object.select_all(action='DESELECT')
    for ob in parts:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.02, scale_to_bounds=True)
    bpy.ops.object.mode_set(mode='OBJECT')
    return root, parts


def export(root, parts):
    bpy.ops.object.select_all(action='DESELECT')
    for ob in [root] + parts:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = root
    path = BASE / 'export' / 'BallRobot.fbx'
    path.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, object_types={'EMPTY', 'MESH'},
        global_scale=1, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
        axis_forward='-Z', axis_up='Y', bake_space_transform=False,
        use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False,
        bake_anim=False, path_mode='AUTO', use_custom_props=True)


def qa(parts):
    sys.path.insert(0, str(HELPERS))
    import qa_check
    report = qa_check.run(objects=[o.name for o in parts], profile='game')
    (REVIEW / 'qa.json').write_text(json.dumps(report, indent=2))
    print('QA_RESULT ' + json.dumps(report))
    return report


def review(parts):
    sys.path.insert(0, str(HELPERS))
    import review_shots
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.background_type = 'WORLD'
    sc.world.color = (0.12, 0.14, 0.17)
    sc.display.shading.show_shadows = True
    sc.display.shading.show_cavity = True
    sc.display.shading.cavity_type = 'BOTH'
    sc.display.shading.show_specular_highlight = True
    sc.view_settings.view_transform = 'AgX'
    # This asset faces -X. Override only this process's view directions, not the helper file.
    review_shots.DIRS.update(front=(-1, 0, 0.15), right=(0, -1, 0.15), three_quarter=(-1, -1, 0.6))
    result = review_shots.run(objects=[o.name for o in parts], out=str(REVIEW / 'robot_sheet.png'),
                             views=['front', 'right', 'top', 'three_quarter'], mode='material', res=700)
    # Stage a real existing club table, shifting its end edge and top to the asset pivot.
    with bpy.data.libraries.load(str(BASE / 'Tables.blend'), link=False) as (source, target):
        target.objects = [n for n in source.objects if n == 'Table_Club' or n.startswith('Table_Club_')]
    table_objects = [o for o in target.objects if o]
    for ob in table_objects:
        sc.collection.objects.link(ob)
    table_root = next(o for o in table_objects if o.name == 'Table_Club')
    table_root.location = (-1.37, 0, -0.76)
    for ob in table_objects:
        if ob.type == 'MESH':
            for mat in ob.data.materials:
                if mat:
                    key = mat.name.split('.')[0]
                    if key in MATS:
                        mat.diffuse_color = MATS[key]
    cd = bpy.data.cameras.new('ReviewCamera')
    cam = bpy.data.objects.new('ReviewCamera', cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    aim = Vector((-0.95, 0, 0.02))
    offset = Vector((1, -1, math.sqrt(2))).normalized() * 4
    cam.location = aim + offset
    cam.rotation_euler = (-offset).to_track_quat('-Z', 'Y').to_euler()
    cd.lens = 47
    sc.render.resolution_x = 1400
    sc.render.resolution_y = 1000
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = 'PNG'
    sc.display.shading.color_type = 'MATERIAL'
    sc.display.shading.show_cavity = True
    sc.render.filepath = str(REVIEW / 'robot_table_overhead.png')
    bpy.ops.render.render(write_still=True)
    # A close mounting detail complements the full-table game-distance shot.
    aim = Vector((-0.035, 0, 0.007))
    offset = Vector((0.9, -1, -0.15)).normalized() * 0.65
    cam.location = aim + offset
    cam.rotation_euler = (-offset).to_track_quat('-Z', 'Y').to_euler()
    cd.lens = 50
    sc.render.filepath = str(REVIEW / 'robot_clamp_detail.png')
    bpy.ops.render.render(write_still=True)
    result['overhead'] = 'robot_table_overhead.png; 45 degrees down, distance 4 m to aim'
    (REVIEW / 'review.json').write_text(json.dumps(result, indent=2))


def run():
    REVIEW.mkdir(parents=True, exist_ok=True)
    bpy.context.preferences.filepaths.save_version = 0
    root, parts = build()
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ Vector(c) for o in parts for c in o.bound_box]
    lo = [min(p[i] for p in pts) for i in range(3)]
    hi = [max(p[i] for p in pts) for i in range(3)]
    counts = {o.name: len(o.data.polygons) for o in parts}
    report = dict(spec=SPEC, triangles=sum(counts.values()), triangle_counts=counts,
                  materials=[o.data.materials[0].name for o in parts],
                  vertices=sum(len(o.data.vertices) for o in parts),
                  bounds_min_m=lo, bounds_max_m=hi,
                  dimensions_m=[hi[i] - lo[i] for i in range(3)],
                  root_location=list(root.location), textures=0)
    assert report['triangles'] <= 3000, report
    assert len(parts) <= 4, report
    assert hi[0] - lo[0] <= 0.30 and hi[1] - lo[1] <= 0.30, report
    export(root, parts)
    bpy.ops.wm.save_as_mainfile(filepath=str(BASE / 'BallRobot.blend'))
    report['qa_pass'] = qa(parts)['pass']
    (REVIEW / 'metrics.json').write_text(json.dumps(report, indent=2))
    print('METRICS ' + json.dumps(report))
    review(parts)
    assert report['qa_pass'], 'Required game QA failed; see review/art004/qa.json'


def verify_export():
    """Independent FBX read-back in a fresh scene; never touches Unity."""
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    bpy.ops.import_scene.fbx(filepath=str(BASE / 'export' / 'BallRobot.fbx'))
    bpy.context.view_layer.update()
    objects = list(bpy.context.scene.objects)
    root = bpy.data.objects['BallRobot']
    parts = list(root.children)
    expected = {'BallRobot_White', 'BallRobot_Metal', 'BallRobot_Rubber', 'BallRobot_Ball'}
    assert {ob.name for ob in parts} == expected
    assert len(objects) == 5 and root.type == 'EMPTY' and root.parent is None
    assert root.location.length < 1e-5
    assert all(ob.type == 'MESH' and len(ob.material_slots) == 1 for ob in parts)
    assert all(ob.data.materials[0].name == ob.name.removeprefix('BallRobot_') for ob in parts)
    assert all(abs(v - 1) < 1e-5 for ob in objects for v in ob.scale)
    pts = [ob.matrix_world @ v.co for ob in parts for v in ob.data.vertices]
    lo = [min(v[i] for v in pts) for i in range(3)]
    hi = [max(v[i] for v in pts) for i in range(3)]
    triangles = sum(len(p.vertices) - 2 for ob in parts for p in ob.data.polygons)
    assert triangles == 2872
    assert abs(lo[2] + 0.065) < 1e-5 and abs(hi[2] - 0.45) < 1e-5
    assert 0.29 < hi[0] - lo[0] <= 0.30 and 0.27 < hi[1] - lo[1] < 0.28
    report = dict(passed=True, triangles=triangles, root=root.name,
                  children=sorted(expected), bounds_min_m=lo, bounds_max_m=hi,
                  root_location_m=list(root.location), unit_scale=1,
                  checks=['hierarchy and exact part/material names', 'no cameras, lights or table',
                          'triangle count', 'metre dimensions', 'table-plane origin', 'unit scales'])
    (REVIEW / 'fbx_roundtrip.json').write_text(json.dumps(report, indent=2))
    print('FBX_ROUNDTRIP ' + json.dumps(report))


if __name__ == '__main__':
    import traceback
    code = 0
    try:
        if '--verify-export' in sys.argv:
            verify_export()
        else:
            run()
    except Exception:
        traceback.print_exc()
        code = 1
    finally:
        # All synchronous saves/renders and JSON file writes have finished here.
        # Avoid Blender's audio/add-on teardown, which hangs in the restricted host.
        print('ART004_PROCESS_EXIT ' + str(code), flush=True)
        sys.stdout.flush()
        sys.stderr.flush()
        os._exit(code)
