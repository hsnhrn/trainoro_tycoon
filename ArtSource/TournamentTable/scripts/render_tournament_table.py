"""Render ART-015 PNGs without adding review geometry to the saved asset.

Run from any directory:
  blender -b TournamentTable.blend -t 2 --python-exit-code 1 \
    -P scripts/render_tournament_table.py -- studio
Use studio, comparison or game. Run groups sequentially to limit memory.
Optionally list individual studio views, for example -- studio front end.
"""
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from build_tournament_table import LENGTH, NAME, ROOT, WIDTH, points, run_and_exit
from build_tables import build as build_classic

VIEWS = {
    "front": (0, -1, 0),
    "end": (1, 0, 0),
    "three_quarter": (.64, -1, .53),
    "top": (0, 0, 1),
}


def aim(camera, axis, centre, distance):
    camera.location = centre + distance*axis
    camera.rotation_euler = (-axis).to_track_quat("-Z", "Y").to_euler()


def flat_material(name, colour, roughness):
    material = bpy.data.materials.new(name)
    material.diffuse_color = (*colour, 1)
    shader = material.node_tree.nodes["Principled BSDF"]
    shader.inputs["Base Color"].default_value = material.diffuse_color
    shader.inputs["Roughness"].default_value = roughness
    return material


def setup(scene):
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.max_bounces = 5
    scene.cycles.use_denoising = True
    scene.render.threads_mode = "FIXED"
    scene.render.threads = 2
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"
    scene.view_settings.view_transform = "AgX"
    scene.world.use_nodes = True
    background = scene.world.node_tree.nodes["Background"]
    background.inputs["Color"].default_value = (.58, .66, .72, 1)
    background.inputs["Strength"].default_value = .52
    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    scene.collection.objects.link(camera)
    scene.camera = camera

    for name, pos, size, power, colour in (
        ("Key", (-2.2, -3.4, 4.7), 3.2, 650, (1, .93, .87)),
        ("Fill", (3.4, -1.5, 3.8), 3.5, 500, (.83, .91, 1)),
        ("Rim", (1.7, 3, 5), 3, 720, (1, .97, .90)),
        ("Low Fill", (-.9, -3.2, 1.4), 2.8, 95, (1, .95, .88)),
    ):
        data = bpy.data.lights.new(name, "AREA")
        data.energy, data.shape, data.size, data.color = power, "DISK", size, colour
        light = bpy.data.objects.new(name, data)
        scene.collection.objects.link(light)
        light.location = pos
        light.rotation_euler = (-light.location).to_track_quat("-Z", "Y").to_euler()
    return camera


def image(name, size, samples=16):
    scene = bpy.context.scene
    scene.cycles.samples = samples
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.filepath = str(ROOT / "review" / f"{name}.png")
    bpy.ops.render.render(write_still=True)


def box(name, material, location, size):
    bpy.ops.mesh.primitive_cube_add(size=1, location=location)
    ob = bpy.context.object
    ob.name = name
    # Primitive size is 1 m, so these are the final length, width and height.
    ob.scale = size
    ob.data.materials.append(material)
    return ob


def ground():
    mat = flat_material("Studio Floor", (.175, .203, .232), .79)
    return box("Studio Ground", mat, (0, 0, -.031), (200, 200, .06))


def frame(camera, roots, direction, size, padding=1.16):
    axis = Vector(direction).normalized()
    rotation = (-axis).to_track_quat("-Z", "Y")
    inverse = rotation.inverted()
    bpy.context.view_layer.update()
    projected = [inverse @ co for root in roots for co in points(root.children)]
    lo, hi = [Vector([fn(v[i] for v in projected) for i in range(3)]) for fn in (min, max)]
    aim(camera, axis, rotation @ ((lo+hi)/2), 5)
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = padding*max(hi.x-lo.x, (hi.y-lo.y)*size[0]/size[1])


def studio(camera, table, views):
    floor = ground()
    for name in views:
        if name == "walk":
            continue
        direction = VIEWS[name]
        floor.hide_render = name in ("front", "end")
        size = (1120, 560) if name == "front" else (1040, 690)
        if name == "top":
            # Make X horizontal and keep the near long side at the bottom.
            camera.rotation_euler = (0, 0, 0)
            camera.location = (0, 0, 5)
            camera.data.type = "ORTHO"
            camera.data.ortho_scale = 3.25
        else:
            frame(camera, [table], direction, size)
        image(f"{NAME}_{name}", size)

    if "walk" not in views:
        return
    floor.hide_render = False
    horizontal = Vector((.44, -1, 0)).normalized()
    camera.location = horizontal*3 + Vector((0, 0, 1.6))
    target = Vector((0, 0, .48))
    camera.rotation_euler = (target-camera.location).to_track_quat("-Z", "Y").to_euler()
    camera.data.type = "PERSP"
    camera.data.lens = 34
    image("Walk_Mode_3m", (1280, 820), samples=24)


def directional_light(name, direction, energy, angle, color):
    data = bpy.data.lights.new(name, "SUN")
    data.energy, data.angle, data.color = energy, math.radians(angle), color
    ob = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(ob)
    ob.rotation_euler = (-Vector(direction)).to_track_quat("-Z", "Y").to_euler()


def comparison(camera, table):
    classic, _ = build_classic("Table_Competition", LENGTH, WIDTH, "competition")
    ground()
    direction = Vector(VIEWS["three_quarter"]).normalized()
    screen_right = (-direction).to_track_quat("-Z", "Y") @ Vector((1, 0, 0))
    classic.location = -1.72*screen_right
    table.location = 1.72*screen_right
    for ob in list(bpy.context.scene.objects):
        if ob.type == "LIGHT":
            bpy.data.objects.remove(ob, do_unlink=True)
    # Directional sources give both objects the same incidence and intensity.
    directional_light("Key", (-.50, -.75, 1.30), 1.75, 25, (1, .94, .88))
    directional_light("Rim", (.72, .59, 1.0), 1.30, 30, (.82, .91, 1))
    size = (1540, 580)
    frame(camera, [classic, table], direction, size, padding=1.11)
    image("Comparison_Classic_Left_Tournament_Right", size, samples=24)


def load_court_furniture():
    hall = ROOT.parent / "TournamentHall/TournamentHall.blend"
    names = {"CourtBarrier", "SpectatorStand", "ScorerTable"}
    with bpy.data.libraries.load(str(hall), link=False) as (source, target):
        available = set(source.objects)
        assert names <= available
        target.objects = sorted(n for n in available
                                if any(n == root or n.startswith(root+"_") for root in names))
    return {ob.name: ob for ob in target.objects if ob.name in names}


def place(source, name, xy, yaw=0, width_scale=1):
    scene = bpy.context.scene
    root = bpy.data.objects.new(name, None)
    scene.collection.objects.link(root)
    root.location = (*xy, 0)
    root.rotation_euler.z = math.radians(yaw)
    root.scale.x = width_scale
    for part in source.children:
        copy = part.copy()
        scene.collection.objects.link(copy)
        copy.parent = root
        copy.hide_render = False
    assert root.children


def game(camera):
    furniture = load_court_furniture()
    hall = flat_material("Hall Floor", (.075, .132, .153), .65)
    court = flat_material("Court Floor", (.158, .098, .083), .77)
    tape = flat_material("Court Marking", (.52, .48, .42), .8)
    box("12 × 16 m Hall Floor", hall, (0, 0, -.072), (16, 12, .14))
    box("Court Surface", court, (0, 0, -.003), (14, 7, .006))
    for side in (-1, 1):
        box("Court Long Marking", tape, (0, side*3.23, .0005), (13.47, .024, .001))
        box("Court End Marking", tape, (side*6.746, 0, .0005), (.024, 6.484, .001))

    barrier = furniture["CourtBarrier"]
    for side in (-1, 1):
        for i in range(7):
            place(barrier, f"Long Barrier {side} / {i}", ((i-3)*2, side*3.5),
                  yaw=0 if side == 1 else 180)
        for i, (y, width) in enumerate(((-2.51, 2), (-.51, 2), (1.49, 2), (2.99, 1))):
            place(barrier, f"End Barrier {side} / {i}", (side*7, y),
                  yaw=-90 if side == 1 else 90, width_scale=width/2)
    place(furniture["SpectatorStand"], "Spectators", (-1.75, 4.82))
    place(furniture["ScorerTable"], "Officials", (1.70, -4.64), yaw=180)

    scene = bpy.context.scene
    # Spread the studio softboxes over the full hall.
    for light in bpy.data.lights:
        ob = bpy.data.objects.get(light.name)
        if ob is not None:
            ob.location *= 2.5
            ob.rotation_euler = (-ob.location).to_track_quat("-Z", "Y").to_euler()
            light.size *= 2.7
            light.energy *= 6.4
    axis = Vector((.55, -1, math.hypot(.55, 1))).normalized()
    aim(camera, axis, Vector((0, 0, .05)), 14)
    camera.data.type = "PERSP"
    camera.data.lens = 21.5
    camera.data.shift_y = -.155
    scene.view_settings.look = "AgX - Medium High Contrast"
    scene.view_settings.exposure = -.38
    image("Game_View_14m", (1600, 1320), samples=16)


def render():
    group, *views = sys.argv[sys.argv.index("--")+1:]
    scene = bpy.context.scene
    camera = setup(scene)
    table = bpy.data.objects[NAME]
    if group == "studio":
        studio(camera, table, views or [*VIEWS, "walk"])
    elif group == "comparison":
        comparison(camera, table)
    else:
        assert group == "game", group
        game(camera)


if __name__ == "__main__":
    run_and_exit(render)
