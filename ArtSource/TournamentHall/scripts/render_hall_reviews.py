"""Render ART-012 reviews using the ART-011 Cycles studio.

    blender -b TournamentHall.blend -t 2 --python-exit-code 1 \
        -P scripts/render_hall_reviews.py -- TrophyCabinet

Choose one model, "game" or "seated" per process. The review-only scene
geometry is built in memory and never saved to the furniture source file.
"""
import json
import math
from pathlib import Path
import sys

import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from build_tournament_hall import MODEL_SPECS, ROOT, Item, flat_material, run_and_exit
sys.path.insert(0, str(ROOT.parent / "RepairProps/scripts"))
from render_reviews import VIEWS, aim, floor, setup, table_stand_in


def render_image(scene, name, size):
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.filepath = str(ROOT/"review"/f"{name}.png")
    bpy.ops.render.render(write_still=True)


def studio(scene, camera, selected):
    ground = floor()
    root = bpy.data.objects[selected]
    if selected == "TrophyCabinet":
        # The front pane picks up a strip highlight while the gold catches the softboxes.
        light = bpy.data.objects["Steel Strip"]
        light.location = (1.45, -1.60, 2.53)
        light.rotation_euler = (Vector((0, -.16, 1.15))-light.location).to_track_quat("-Z", "Y").to_euler()
        light.data.size, light.data.size_y, light.data.energy = .43, 2.50, 42
    for suffix, axis in VIEWS.items():
        ground.hide_render = suffix == "front"
        # Save to this handoff instead of the ART-011 render path.
        direction = Vector(axis).normalized()
        rotation = (-direction).to_track_quat("-Z", "Y")
        bpy.context.view_layer.update()
        points = [rotation.inverted() @ (part.matrix_world @ vertex.co)
                  for part in root.children for vertex in part.data.vertices]
        low, high = [Vector([fn(v[i] for v in points) for i in range(3)]) for fn in (min, max)]
        size = (760, 660)
        centre = rotation @ ((high+low)/2)
        aim(camera, direction, centre, 4)
        camera.data.type = "ORTHO"
        camera.data.ortho_scale = 1.19*max(high.x-low.x, (high.y-low.y)*size[0]/size[1])
        render_image(scene, f"{selected}_{suffix}", size)


def place(name, label, xy, yaw=0, width_scale=1):
    scene = bpy.context.scene
    source = bpy.data.objects[name]
    instance = bpy.data.objects.new(label, None)
    scene.collection.objects.link(instance)
    instance.location = (*xy, 0)
    instance.rotation_euler.z = math.radians(yaw)
    instance.scale.x = width_scale
    for part in source.children:
        copy = part.copy()
        scene.collection.objects.link(copy)
        copy.parent = instance
        copy.hide_render = False
    return instance


def game(scene, camera):
    # A painted 12 x 16 m hall floor and a 7 x 14 m centreline-to-centreline surround.
    b = Item("Review Hall Floor")
    hall = flat_material("Review Teal Floor", (.068, .155, .162)).name
    court = flat_material("Review Court Floor", (.173, .061, .055)).name
    tape = flat_material("Review Court Tape", (.52, .45, .35)).name
    centre_x = -.82
    b.box(hall, (0, 0, -.071), (12, 16, .14))
    b.box(court, (centre_x, 0, -.002), (6.98, 13.98, .004))
    for x in (centre_x-3.42, centre_x+3.42):
        b.box(tape, (x, 0, -.0002), (.021, 13.685, .001))
    for y in (-6.83, 6.83):
        b.box(tape, (centre_x, y, -.0002), (6.818, .021, .001))
    b.finish()
    table = table_stand_in()
    table.rotation_euler.z = math.pi/2
    table.location.x = centre_x

    for side in (-1, 1):
        for index in range(7):
            place("CourtBarrier", f"Long {side} / {index+1}",
                  (centre_x+side*3.5, (index-3)*2), yaw=-side*90)
        for index, (x, panel_width) in enumerate(((-2.51, 2), (-.51, 2), (1.49, 2), (2.99, 1))):
            place("CourtBarrier", f"Short {side} / {index+1}", (centre_x+x, side*7),
                  yaw=0 if side==1 else 180, width_scale=panel_width/2)

    stand_xy = [(4.02, .10), (4.02, 3.10)]
    assert math.dist(*stand_xy) == 3
    for i, xy in enumerate(stand_xy, 1):
        place("SpectatorStand", f"Stand {i}", xy, yaw=-90)
    place("ScorerTable", "Officials", (-5.06, -.46), yaw=90)
    place("TeamBench", "Players", (-5.06, 1.58), yaw=90)
    place("TrophyCabinet", "Display case", (4.93, -5.38), yaw=-44)
    place("WinnersPodium", "Presentation area", (4.74, -7.02), yaw=-63)

    # Reposition the same broad studio lights to cover the full hall.
    for light in bpy.data.lights:
        ob = bpy.data.objects[light.name]
        ob.location *= 2.45
        ob.rotation_euler = (-ob.location).to_track_quat("-Z", "Y").to_euler()
        light.size *= 2.6
        light.energy *= 5.9
    bpy.data.objects["Steel Strip"].hide_render = True
    axis = Vector((-.58, -1, math.hypot(.58, 1))).normalized()
    aim(camera, axis, Vector((0, -.27, .02)), 14)
    camera.data.type = "PERSP"
    camera.data.lens = 20.5
    camera.data.shift_x = .054
    camera.data.shift_y = -.153
    scene.view_settings.look = "AgX - Medium High Contrast"
    scene.view_settings.exposure = -.38
    scene.cycles.samples = 8
    render_image(scene, "Game_View_14m", (1280, 1086))


def ellipsoid(material, centre, radii, along=None):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=12, location=centre)
    obj = bpy.context.object
    obj.scale = radii
    if along is not None:
        obj.rotation_euler = along.to_track_quat("Z", "Y").to_euler()
    obj.data.materials.append(material)
    for face in obj.data.polygons:
        face.use_smooth = True


def seated(scene, camera):
    floor()
    data = json.loads((ROOT/"review/seats.json").read_text())
    pose = next(seat for seat in data["seats"] if seat["row"] == 1 and seat["column"] == 4)
    origin = Vector(pose["position_xyz_m"])
    tread = pose["step_z_m"]
    skin = flat_material("Review Mannequin Skin", (.47, .28, .17), .56)
    jersey = flat_material("Review Mannequin Jersey", (.59, .25, .085), .79)
    pants = flat_material("Review Mannequin Trousers", (.075, .096, .10), .78)
    shoe = flat_material("Review Mannequin Shoes", (.70, .69, .62), .66)
    hair = flat_material("Review Mannequin Hair", (.058, .042, .038), .68)

    def form(mat, local, radii, along=None):
        ellipsoid(mat, origin+Vector(local), radii, along)

    def limb(mat, start, end, width, depth, extra):
        a, b = Vector(start), Vector(end)
        form(mat, (a+b)/2, (width, depth, (b-a).length/2+extra), b-a)

    # Adult segment lengths scaled from a 1.75 m standing height.
    pelvis_z = .105
    thigh, shin, torso, neck, head = (.426, .414, .518, .078, .225)
    form(pants, (0, .034, pelvis_z), (.152, .116, .106))
    limb(jersey, (0, .04, pelvis_z+.115), (0, .097, pelvis_z+torso-.105), .178, .110, .114)
    form(skin, (0, .080, pelvis_z+torso+neck*.21), (.053, .049, neck*.8))
    head_z = pelvis_z+torso+neck+head/2-.022
    form(skin, (0, .064, head_z), (.086, .086, head/2))
    form(hair, (0, .084, head_z+.052), (.085, .079, .062))
    for side in (-1, 1):
        x = .081*side
        hip = (x, .051, pelvis_z+.016)
        knee = (x*1.17, hip[1]-thigh, .050)
        ankle_z = tread+.073-origin.z
        ankle = (x*1.19, knee[1]+math.sqrt(shin**2-(knee[2]-ankle_z)**2), ankle_z)
        limb(pants, hip, knee, .083, .080, .037)
        limb(pants, knee, ankle, .062, .067, .022)
        form(shoe, (ankle[0], ankle[1]-.028, tread+.044-origin.z), (.068, .127, .044))
        shoulder = (side*.159, .067, .548)
        elbow = (side*.205, .014, .294)
        wrist = (side*.175, -.224, .169)
        limb(jersey, shoulder, Vector(shoulder).lerp(elbow, .53), .076, .071, .049)
        limb(skin, Vector(shoulder).lerp(elbow, .57), elbow, .050, .050, .029)
        limb(skin, elbow, wrist, .043, .043, .031)
        form(skin, (wrist[0], wrist[1]-.042, wrist[2]-.028), (.04, .062, .032))

    bpy.data.objects["Steel Strip"].hide_render = True
    axis = Vector((.83, -1, .53)).normalized()
    aim(camera, axis, Vector((.40, -.42, .69)), 4.2)
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = 2.55
    scene.cycles.samples = 18
    render_image(scene, "SpectatorStand_Seated_Closeup", (1050, 900))


def render():
    args = sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else []
    assert len(args) == 1 and args[0] in {*MODEL_SPECS, "game", "seated"}
    selected = args[0]
    scene = bpy.context.scene
    camera, strip = setup(scene)
    scene.cycles.transparent_max_bounces = 10
    strip.hide_render = selected != "TrophyCabinet"
    visible = "SpectatorStand" if selected == "seated" else selected
    for name in MODEL_SPECS:
        bpy.data.collections[name].hide_viewport = False
        for part in bpy.data.objects[name].children:
            part.hide_render = name != visible

    if selected == "game":
        game(scene, camera)
    elif selected == "seated":
        seated(scene, camera)
    else:
        studio(scene, camera, selected)


if __name__ == "__main__":
    run_and_exit(render)
