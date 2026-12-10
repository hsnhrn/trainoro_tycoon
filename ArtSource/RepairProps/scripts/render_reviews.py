"""Render the 11 ART-011 review PNGs from RepairProps.blend.

Run Blender -b RepairProps.blend -t 2 --python-exit-code 1 -P <this script>.
The optional -- <group> argument renders one group per process for low-memory use.
Groups are Toolbox, Spanner, WarningCone, comparison and game.
The studio, game stand-in and comparison bat exist only during the render.
"""
from pathlib import Path
import math
import sys

import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from build_repair_props import MODEL_SPECS, ROOT, Item, flat_material, run_and_exit

BAT_SOURCE = ROOT.parent/"Equipment/TableTennisBat.blend"
VIEWS = {"front": (0, -1, 0), "three_quarter": (.63, -1, .61), "top": (0, 0, 1)}


def setup(scene):
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 10
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 5
    scene.render.threads_mode = "FIXED"
    scene.render.threads = 2
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"
    scene.view_settings.view_transform = "AgX"
    scene.world.use_nodes = True
    background = scene.world.node_tree.nodes["Background"]
    background.inputs["Color"].default_value = (.58, .66, .72, 1)
    background.inputs["Strength"].default_value = .58
    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    scene.collection.objects.link(camera)
    scene.camera = camera

    for name, pos, size, power, colour in [
        ("Key", (-2.2, -3.4, 4.7), 3.2, 650, (1, .92, .85)),
        ("Fill", (3.4, -1.5, 3.8), 3.5, 500, (.83, .91, 1)),
        ("Rim", (1.7, 3, 5), 3, 720, (1, .97, .90)),
    ]:
        data = bpy.data.lights.new(name, "AREA")
        data.energy, data.shape, data.size, data.color = power, "DISK", size, colour
        light = bpy.data.objects.new(name, data)
        scene.collection.objects.link(light)
        light.location = pos
        light.rotation_euler = (-light.location).to_track_quat("-Z", "Y").to_euler()
    # A strip along the face of the steel gives the spanner a broad reflection.
    data = bpy.data.lights.new("Steel Strip", "AREA")
    data.energy, data.shape, data.size, data.size_y = 32, "RECTANGLE", .32, .75
    strip = bpy.data.objects.new("Steel Strip", data)
    scene.collection.objects.link(strip)
    strip.location = (.12, -.80, .16)
    strip.rotation_euler = (-strip.location).to_track_quat("-Z", "Y").to_euler()
    return camera, strip


def floor():
    mat = flat_material("Studio Floor", (.18, .22, .26))
    bpy.ops.mesh.primitive_plane_add(size=200, location=(0, 0, -.0008))
    floor_object = bpy.context.object
    floor_object.name = "Review Floor"
    floor_object.data.materials.append(mat)
    return floor_object


def aim(camera, axis, centre, distance):
    camera.location = centre + distance*axis
    camera.rotation_euler = (-axis).to_track_quat("-Z", "Y").to_euler()


def save_render(scene, name, size):
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.filepath = str(ROOT/"review"/f"{name}.png")
    bpy.ops.render.render(write_still=True)


def ortho(scene, camera, name, roots, direction, size=(720, 640), padding=1.24):
    axis = Vector(direction).normalized()
    rotation = (-axis).to_track_quat("-Z", "Y")
    inverse = rotation.inverted()
    bpy.context.view_layer.update()
    points = [inverse @ (obj.matrix_world @ v.co) for root in roots for obj in root.children_recursive
              if obj.type == "MESH" for v in obj.data.vertices]
    lo, hi = [Vector([fn(p[i] for p in points) for i in range(3)]) for fn in (min, max)]
    centre = rotation @ ((lo+hi)/2)
    aim(camera, axis, centre, 3)
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = padding*max(hi.x-lo.x, (hi.y-lo.y)*size[0]/size[1])
    save_render(scene, name, size)


def table_stand_in():
    table = Item("Review Table")
    surface = flat_material("Review Table Blue", (.038, .146, .31)).name
    frame = flat_material("Review Table Frame", (.075, .093, .108)).name
    net = flat_material("Review Table Net", (.115, .163, .22)).name
    line = flat_material("Review Table Lines", (.78, .82, .84)).name
    table.box(surface, (0, 0, .738), (2.74, 1.525, .042))
    table.box(frame, (0, 0, .692), (2.61, 1.39, .060))
    for y in (-.7435, .7435):
        table.box(line, (0, y, .7595), (2.718, .016, .001))
    for x in (-1.351, 1.351):
        table.box(line, (x, 0, .75945), (.016, 1.475, .0011))
    table.box(line, (0, 0, .7595), (2.685, .004, .001))
    for x in (-.97, .97):
        for y in (-.50, .50):
            table.box(frame, (x, y, .35), (.052, .052, .68), bevel=.006)
            table.box(frame, (x, y, .019), (.13, .079, .038), bevel=.006)
        table.box(frame, (x, 0, .24), (.035, 1.02, .051))
    for y in (-.50, .50):
        table.box(frame, (0, y, .534), (1.92, .040, .055))
    for y in (-.786, .786):
        table.box(frame, (0, y, .831), (.022, .027, .166), bevel=.004)
    # Open mesh is approximated with rails and thin vertical threads for this review.
    for i in range(1, 49):
        y = (i-24.5)*.032
        table.box(net, (0, y, .837), (.003, .005, .138))
    for z in (.775, .797, .819, .841, .863, .885):
        table.box(net, (0, 0, z), (.004, 1.56, .006))
    table.box(line, (0, 0, .904), (.012, 1.57, .009))
    return table.finish()


def render():
    scene = bpy.context.scene
    camera, strip = setup(scene)
    args = sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else []
    groups = {*MODEL_SPECS, "comparison", "game"}
    assert len(args) <= 1 and (not args or args[0] in groups), args
    selected = args[0] if args else None
    ground = floor()
    roots = {name: bpy.data.objects[name] for name in MODEL_SPECS}
    for name in roots:
        bpy.data.collections[name].hide_viewport = False

    for name, root in roots.items():
        if selected and selected != name:
            continue
        strip.hide_render = name != "Spanner"
        for other in roots.values():
            for child in other.children:
                child.hide_render = other != root
        for suffix, axis in VIEWS.items():
            ground.hide_render = name == "Spanner" or suffix == "front"
            ortho(scene, camera, f"{name}_{suffix}", [root], axis)

    if not selected or selected == "comparison":
        strip.hide_render = False
        for root in roots.values():
            for child in root.children:
                child.hide_render = True
        # Equal-scale orthographic comparison using the actual ART-009 source and packed atlas.
        with bpy.data.libraries.load(str(BAT_SOURCE), link=False) as (available, appended):
            appended.objects = [name for name in available.objects
                                if name in {"TableTennisBat", "TableTennisBat_Bat"}]
        for obj in appended.objects:
            scene.collection.objects.link(obj)
        bat = bpy.data.objects["TableTennisBat"]
        assert bat.children and all(obj.type == "MESH" for obj in bat.children)
        bat.location = (-.075, 0, .0485)
        spanner = roots["Spanner"]
        spanner.location = (.078, 0, .080)
        for child in spanner.children:
            child.hide_render = False
        ground.hide_render = True
        ortho(scene, camera, "Spanner_and_ART009_Bat", [bat, spanner], (0, -1, 0), (920, 790))
        for obj in [bat, *bat.children, *spanner.children]:
            obj.hide_render = True

    if selected and selected != "game":
        return

    strip.hide_render = True
    for child in roots["Spanner"].children:
        child.hide_render = True
    ground.hide_render = False
    ground.data.materials[0] = flat_material("Sports Hall Floor", (.075, .19, .197), .74)
    table_stand_in()
    toolbox = roots["Toolbox"]
    toolbox.location = (.19, -1.115, 0)
    toolbox.rotation_euler.z = math.radians(-13)
    cone = roots["WarningCone"]
    cone.location = (-1.65, -1.035, 0)
    second = bpy.data.objects.new("Second Warning Cone", None)
    scene.collection.objects.link(second)
    second.location = (1.65, 1.035, 0)
    second.rotation_euler.z = math.radians(26)
    for root in (toolbox, cone):
        for child in root.children:
            child.hide_render = False
    for part in cone.children:
        instance = part.copy()
        scene.collection.objects.link(instance)
        instance.parent = second

    camera.data.type = "PERSP"
    camera.data.lens = 47
    azimuth = math.radians(29)
    axis = Vector((math.sin(azimuth), -math.cos(azimuth), 1)).normalized()
    aim(camera, axis, Vector((0, -.08, .35)), 6)
    save_render(scene, "Game_View_6m", (1280, 960))


if __name__ == "__main__":
    run_and_exit(render)
