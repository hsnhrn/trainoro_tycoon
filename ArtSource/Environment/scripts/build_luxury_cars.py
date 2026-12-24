"""ART-021 original low-poly luxury cars (built by Claude while Codex is unavailable).
Same conventions as ART-005 (build_environment.py): metres, base-centred ground pivot, front along Blender -Y,
one child per material named <Model>_<Material>, FBX axis_forward -Z / axis_up Y. Materials: CarPaint (Unity tints it),
CarGlass (windows, tyres, dark trim), CarChrome (thin bright trim, rims, exhausts). No brands, badges or plate text.
Run: blender -b -noaudio --threads 2 --python-exit-code 1 -P build_luxury_cars.py -- --mode build|review|verify
"""
import argparse
import json
import math
import os
from pathlib import Path
import sys
import traceback

import bpy
from mathutils import Vector

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import build_environment as env  # helpers only (its main is guarded)
import kit
import qa_check
import review_shots

BASE = env.BASE
REVIEW = BASE / 'review/art021'
BLEND = BASE / 'blend/luxury_cars.blend'
env.COLOURS['CarChrome'] = (.80, .82, .85, 1)
kit.MATS['CarChrome'] = env.COLOURS['CarChrome']
LIMIT = 1800
EXPECTED = ['CarPaint', 'CarGlass', 'CarChrome']
TARGET = {  # Blender X × Y × Z body size (m) from the handoff, mirrors excluded
    'Car_LuxurySaloon': (1.95, 5.20, 1.48), 'Car_LuxuryCoupe': (1.95, 4.75, 1.30),
    'Car_LuxurySUV': (2.00, 5.05, 1.78), 'Car_Roadster': (1.90, 4.40, 1.25)}

box, cylinder, solid = env.box, env.cylinder, env.solid


def body(b, length, half, zb, axles, arch, top):
    """Side profile (y, z) extruded across the width, with open wheel arches; the ends taper in plan.
    Each side is split into a flat middle panel and two end panels so the taper never bends the side."""
    front, rear = -length / 2, length / 2
    yc = length / 2 - .38
    upper = [(front, zb)] + top + [(rear, zb)]
    line = [upper[0]]
    for (y0, z0), (y1, z1) in zip(upper, upper[1:]):
        for c in (-yc, yc):
            if y0 < c < y1:
                line.append((c, z0 + (z1 - z0) * (c - y0) / (y1 - y0)))
        line.append((y1, z1))
    it, it2 = line.index(next(p for p in line if p[0] == -yc)), line.index(next(p for p in line if p[0] == yc))
    profile = line + [(yc, zb)]
    for cy in sorted(axles, reverse=True):  # bottom edge runs rear -> front
        for k in range(7):
            a = k * math.pi / 6
            profile.append((cy + arch * math.cos(a), zb + arch * math.sin(a)))
    profile.append((-yc, zb))
    n = len(profile)
    ib2, ib = len(line), n - 1
    panels = [list(range(ib, n)) + list(range(0, it + 1)),
              list(range(it, it2 + 1)) + list(range(ib2, ib + 1)),
              list(range(it2, ib2 + 1))]
    verts = []
    for sign in (-1, 1):
        for y, z in profile:
            end = max(0.0, abs(y) - yc) / .38
            verts.append((sign * (half - .15 * end * end), y, z))
    faces = [tuple(reversed(f)) for f in panels] + [tuple(n + i for i in f) for f in panels]
    faces += [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    solid(b, 'CarPaint', verts, faces)


def glasshouse(b, outline, half, belt, roof=None, roof_mat='CarPaint'):
    """Glass prism (narrower with height: tumblehome) plus a thin roof skin over it."""
    n = len(outline)
    vs = []
    for sign in (-1, 1):
        for y, z in outline:
            vs.append((sign * (half - .09 - (z - belt) * .30), y, z))
    faces = [tuple(reversed(range(n))), tuple(n + i for i in range(n))]
    faces += [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    solid(b, 'CarGlass', vs, faces)
    if roof:
        y0, y1, z = roof
        w = 2 * (half - .09 - (z - belt) * .30) + .02
        box(b, roof_mat, (0, (y0 + y1) / 2, z + .012), (w, y1 - y0 + .04, .03), bevel=.01)


def wheels(b, half, axles, r):
    for y in axles:
        for s in (-1, 1):
            b.cyl('CarGlass', (s * (half - .13), y, r), r, .27, axis='X', segments=12)          # tyre
            b.cyl('CarChrome', (s * (half + .010), y, r), r * .72, .020, axis='X', segments=10)  # rim face
            b.cyl('CarGlass', (s * (half + .024), y, r), r * .30, .012, axis='X', segments=8)    # dark hub well
            for k in range(5):                                                              # spokes
                a = k * math.tau / 5
                c = (s * (half + .027), y + math.sin(a) * r * .50, r + math.cos(a) * r * .50)
                b.box('CarChrome', c, (.012, .06, r * .44), rot_x=-a)


def trims(b, length, half, belt, glass_y0, glass_y1, grille, lamp_z, tail_z, zb, axles, arch, exhausts=True, handles=()):
    front, rear = -length / 2, length / 2
    # Dark underbody and side sills so the car is not see-through below the body line.
    box(b, 'CarGlass', (0, 0, (.13 + zb + .02) / 2), (2 * (half - .28), length - .30, zb + .02 - .13))
    y0, y1 = min(axles) + arch + .02, max(axles) - arch - .02
    for s in (-1, 1):
        box(b, 'CarGlass', (s * (half - .04), (y0 + y1) / 2, (.15 + zb + .02) / 2), (.05, y1 - y0, zb + .02 - .15))
    fw = half - .15  # tapered front / rear face half-width
    # Chrome window line along the belt, each side (proud of the side, never coplanar).
    for s in (-1, 1):
        box(b, 'CarChrome', (s * (half + .006), (glass_y0 + glass_y1) / 2, belt + .012), (.02, glass_y1 - glass_y0, .022))
        for y in handles:
            box(b, 'CarChrome', (s * (half + .006), y, belt - .10), (.022, .15, .026))
        box(b, 'CarPaint', (s * (half + .07), glass_y0 + .18, belt + .07), (.16, .20, .11), bevel=.025)  # mirror pod
    # Grille: dark panel framed in chrome.
    gw, gz0, gz1 = grille
    box(b, 'CarGlass', (0, front - .012, (gz0 + gz1) / 2), (gw, .04, gz1 - gz0))
    for x in (-gw / 2, gw / 2):
        box(b, 'CarChrome', (x, front - .027, (gz0 + gz1) / 2), (.035, .036, gz1 - gz0 + .045))
    for z in (gz0, gz1):
        box(b, 'CarChrome', (0, front - .026, z), (gw + .045, .03, .035))
    for k in range(1, 6):  # vertical slats: reads as a grille, never as a number plate
        box(b, 'CarChrome', (-gw / 2 + k * gw / 6, front - .030, (gz0 + gz1) / 2), (.02, .02, gz1 - gz0 - .01))
    # Slim lamp strips front and a full-width tail strip.
    lx0, lx1 = gw / 2 + .05, fw - .03
    for s in (-1, 1):
        box(b, 'CarChrome', (s * (lx0 + lx1) / 2, front - .015, lamp_z), (lx1 - lx0, .05, .045))
    box(b, 'CarGlass', (0, rear + .025, tail_z), (2 * fw - .08, .035, .07))
    box(b, 'CarChrome', (0, rear + .045, tail_z), (2 * fw - .30, .02, .018))
    if exhausts:
        for s in (-1, 1):
            cylinder(b, 'CarChrome', (s * .55, rear - .12, zb - .03), (s * .55, rear + .06, zb - .03), .045, segments=8)


def saloon(b):
    L, half, r, axles, belt = 5.20, .975, .37, (-1.65, 1.50), .98
    body(b, L, half, r, axles, r + .07,
         [(-2.6, .70), (-2.45, .82), (-.75, .93), (1.85, belt), (2.48, .95), (2.6, .80)])
    glasshouse(b, [(-.75, belt - .06), (-.05, 1.46), (1.05, 1.465), (1.85, belt - .06)], half, belt, roof=(-.05, 1.05, 1.455))
    wheels(b, half, axles, r)
    trims(b, L, half, belt, -.70, 1.80, (.82, .40, .68), .64, .74, r, axles, r + .07, handles=(.05, .95))


def coupe(b):
    L, half, r, axles, belt = 4.75, .975, .36, (-1.45, 1.35), .88
    body(b, L, half, r, axles, r + .06,
         [(-2.375, .60), (-2.23, .75), (-1.45, .82), (-.55, .86), (2.1, belt), (2.375, .76)])
    glasshouse(b, [(-.55, belt - .06), (.15, 1.285), (.62, 1.285), (2.08, belt - .03)], half, belt, roof=(.15, .62, 1.275))
    wheels(b, half, axles, r)
    trims(b, L, half, belt, -.50, 2.05, (.70, .30, .56), .52, .70, r, axles, r + .06, handles=(.70,))


def suv(b):
    L, half, r, axles, belt = 5.05, 1.0, .38, (-1.55, 1.50), 1.14
    body(b, L, half, r + .02, axles, r + .09,
         [(-2.525, .96), (-2.40, 1.05), (-.95, 1.12), (2.45, belt), (2.525, 1.05)])
    glasshouse(b, [(-.95, belt - .06), (-.40, 1.73), (2.15, 1.745), (2.42, belt - .04)], half, belt, roof=(-.40, 2.15, 1.735))
    wheels(b, half, axles, r)
    trims(b, L, half, belt, -.90, 2.35, (1.00, .52, .92), .86, 1.00, r + .02, axles, r + .09, handles=(-.05, .95))
    # Roof rails (chrome) on short posts.
    for s in (-1, 1):
        x = s * (half - .09 - (1.735 - belt) * .30 - .02)
        box(b, 'CarChrome', (x, .90, 1.79), (.035, 2.30, .035))
        for y in (-.20, 2.0):
            box(b, 'CarChrome', (x, y, 1.765), (.03, .05, .04))


def roadster(b):
    L, half, r, axles, belt = 4.40, .95, .35, (-1.35, 1.25), .84
    body(b, L, half, r, axles, r + .06,
         [(-2.2, .58), (-2.05, .73), (-1.35, .80), (-.30, .84), (1.10, .86), (2.05, .84), (2.2, .70)])
    wheels(b, half, axles, r)
    trims(b, L, half, belt, -.30, 1.10, (.62, .30, .52), .50, .64, r, axles, r + .06, handles=())
    # Raked windscreen in a chrome frame.
    rake = math.radians(32)
    box(b, 'CarGlass', (0, -.16, 1.01), (1.36, .02, .44), rot_x=-rake)
    cylinder(b, 'CarChrome', (-.70, -.04, 1.21), (.70, -.04, 1.21), .022, segments=6)
    for s in (-1, 1):
        cylinder(b, 'CarChrome', (s * .69, -.29, .82), (s * .69, -.04, 1.21), .022, segments=6)
    # Closed cockpit seen from above: dark tub floor, two seats, roll hoops.
    box(b, 'CarGlass', (0, .42, .865), (1.42, 1.18, .05))
    for s in (-1, 1):
        box(b, 'CarGlass', (s * .36, .42, .92), (.50, .50, .12))                       # cushion
        box(b, 'CarGlass', (s * .36, .78, 1.02), (.50, .12, .36), rot_x=math.radians(-12))  # backrest
        env.polyline_tube(b, 'CarChrome', [(s * .60, .95, .86), (s * .60, .95, 1.18), (s * .12, .95, 1.18), (s * .12, .95, .86)], r=.025, sides=6)


BUILDERS = {'Car_LuxurySaloon': saloon, 'Car_LuxuryCoupe': coupe, 'Car_LuxurySUV': suv, 'Car_Roadster': roadster}


HALF = {'Car_LuxurySaloon': .975, 'Car_LuxuryCoupe': .975, 'Car_LuxurySUV': 1.0, 'Car_Roadster': .95}


def body_size(name, parts):
    """Size without the mirror pods (spec sizes exclude mirrors): drop vertices further out than the wheel caps."""
    pts = [ob.matrix_world @ v.co for ob in parts for v in ob.data.vertices]
    pts = [p for p in pts if abs(p.x) <= HALF[name] + .04]
    lo = [min(p[i] for p in pts) for i in range(3)]
    hi = [max(p[i] for p in pts) for i in range(3)]
    return [hi[i] - lo[i] for i in range(3)]


def build():
    env.clear()
    reports, checks = {}, {}
    for i, (name, fn) in enumerate(BUILDERS.items()):
        b = kit.Builder()
        fn(b)
        root, parts = env.finish(b, name)
        root['source'] = 'ART-021; original procedural geometry (Claude); no external assets'
        env.export(root, parts)
        m = env.metrics(root, parts)
        assert m['triangles'] <= LIMIT, (name, m['triangles'])
        assert set(m['materials']) == set(EXPECTED), (name, m['materials'])
        assert abs(m['bounds_min_m'][2]) < 1e-3, (name, 'ground pivot', m['bounds_min_m'])
        q = qa_check.run(objects=[ob.name for ob in parts], profile='game')
        m['qa_pass'] = q['pass']
        m['target_m'] = TARGET[name]
        m['body_size_m'] = body_size(name, parts)
        m['size_vs_target_pct'] = [round((m['body_size_m'][k] / TARGET[name][k] - 1) * 100, 1) for k in range(3)]
        assert all(abs(v) <= 5 for v in m['size_vs_target_pct']), (name, m['size_vs_target_pct'])
        checks[name], reports[name] = q, m
        print('MODEL ' + name + ' ' + json.dumps(dict(tris=m['triangles'], dims=m['body_size_m'], pct=m['size_vs_target_pct'])), flush=True)
        print('QA ' + name + ' ' + json.dumps(dict(passed=q['pass'], errors=q['errors'], warnings=q['warnings'])), flush=True)
        coll = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(coll)
        for ob in [root] + parts:
            for c in list(ob.users_collection): c.objects.unlink(ob)
            coll.objects.link(ob)
        root.location = (i * 3.5, 0, 0)
    (REVIEW / 'qa.json').write_text(json.dumps(checks, indent=2, default=str))
    (BASE / 'export/metrics_art021.json').write_text(json.dumps(reports, indent=2))
    BLEND.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(BLEND))
    assert all(q['pass'] for q in checks.values()), 'QA failed; see review/art021/qa.json'


def reviews():
    bpy.ops.wm.open_mainfile(filepath=str(BLEND))
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.world.color = (.16, .19, .23)
    sh = sc.display.shading
    sh.background_type = 'WORLD'; sh.light = 'STUDIO'; sh.studio_light = 'paint.sl'
    sh.show_shadows = True; sh.show_specular_highlight = True; sh.show_cavity = True
    sh.cavity_type = 'BOTH'; sh.color_type = 'MATERIAL'
    sc.view_settings.view_transform = 'AgX'
    review_shots.DIRS.update(front=(0, -1, .12), right=(1, 0, .12), three_quarter=(1, -1, .65))
    tints = {'black': (.03, .03, .035, 1), 'pearl': (.86, .85, .80, 1), 'blue': (.05, .12, .35, 1)}
    paint = bpy.data.materials['CarPaint']
    out = {}
    for name in BUILDERS:
        root = bpy.data.objects[name]
        parts = list(root.children)
        for tint, col in tints.items():
            paint.diffuse_color = col
            out[f'{name}_{tint}'] = review_shots.run(objects=[o.name for o in parts], out=str(REVIEW / f'{name}_{tint}.png'),
                                                     views=['front', 'right', 'three_quarter'], mode='material', res=512)
            print('REVIEW ' + name + ' ' + tint, flush=True)
    paint.diffuse_color = env.COLOURS['CarPaint']
    car_park(tints)
    (REVIEW / 'reviews.json').write_text(json.dumps(out, indent=2, default=str))


def car_park(tints):
    """The 4 luxury cars and 2 ART-005 cars in 2.5 × 5 m bays, 45° down from 15 m."""
    sc = bpy.context.scene
    for ob in sc.objects: ob.hide_render = True
    for name in ('Car_Hatchback', 'Car_Saloon'):
        bpy.ops.import_scene.fbx(filepath=str(BASE / 'export' / f'{name}.fbx'))
    order = ['Car_Hatchback', 'Car_LuxurySaloon', 'Car_LuxuryCoupe', 'Car_Saloon', 'Car_LuxurySUV', 'Car_Roadster']
    cols = [(.55, .12, .12, 1), tints['black'], tints['blue'], (.57, .60, .60, 1), tints['pearl'], (.60, .05, .07, 1)]
    for i, (name, col) in enumerate(zip(order, cols)):
        root = bpy.data.objects[name]
        root.location = ((i - 2.5) * 2.5, 0, 0)
        for ob in root.children:
            ob.hide_render = False
            mat = ob.data.materials[0]
            if mat.name.startswith('CarPaint'):
                m2 = mat.copy(); m2.diffuse_color = col; ob.data.materials[0] = m2
            else:
                base = mat.name.split('.')[0]
                if base in env.COLOURS: mat.diffuse_color = env.COLOURS[base]
    b = kit.Builder()
    box(b, 'Asphalt', (0, 0, -.055), (18, 12, .10))
    for k in range(7):
        box(b, 'White', ((k - 3) * 2.5, 0, .005), (.065, 5, .008))
    _, parts = b.finish('ReviewLot')
    for ob in parts:
        ob.hide_render = False
        ob.data.materials[0].diffuse_color = env.COLOURS[ob.data.materials[0].name.split('.')[0]]
    cd = bpy.data.cameras.new('LotCamera'); cam = bpy.data.objects.new('LotCamera', cd)
    sc.collection.objects.link(cam); sc.camera = cam
    aim = Vector((0, 0, .6)); offset = Vector((0, -1, 1)).normalized() * 15
    cam.location = aim + offset
    cam.rotation_euler = (-offset).to_track_quat('-Z', 'Y').to_euler()
    cd.lens = 32; cd.clip_end = 200
    sc.render.resolution_x = 1600; sc.render.resolution_y = 1000; sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = 'PNG'
    sc.render.filepath = str(REVIEW / 'car_park.png')
    bpy.ops.render.render(write_still=True)


def verify():
    rep = {}
    original = json.loads((BASE / 'export/metrics_art021.json').read_text())
    for name in BUILDERS:
        env.clear()
        for mat in list(bpy.data.materials): bpy.data.materials.remove(mat)
        bpy.ops.import_scene.fbx(filepath=str(BASE / 'export' / f'{name}.fbx'))
        root = bpy.data.objects[name]; parts = list(root.children)
        assert root.type == 'EMPTY' and root.parent is None and root.location.length < 1e-5
        assert {o.name for o in parts} == {name + '_' + m for m in EXPECTED}, [o.name for o in parts]
        assert all(o.data.materials[0].name == o.name[len(name) + 1:] for o in parts)
        m = env.metrics(root, parts)
        assert m['triangles'] == original[name]['triangles']
        rep[name] = dict(passed=True, triangles=m['triangles'], dimensions_m=m['dimensions_m'])
        print('VERIFIED ' + name, flush=True)
    (REVIEW / 'fbx_roundtrip.json').write_text(json.dumps(rep, indent=2))


if __name__ == '__main__':
    argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    p = argparse.ArgumentParser(); p.add_argument('--mode', choices=['build', 'review', 'verify'], default='build')
    args = p.parse_args(argv); code = 0
    try:
        REVIEW.mkdir(parents=True, exist_ok=True); (BASE / 'export').mkdir(parents=True, exist_ok=True)
        {'build': build, 'review': reviews, 'verify': verify}[args.mode]()
    except BaseException:
        traceback.print_exc(); code = 1
    finally:
        print('ART021_PROCESS_EXIT ' + str(code), flush=True)
        sys.stdout.flush(); sys.stderr.flush(); os._exit(code)
