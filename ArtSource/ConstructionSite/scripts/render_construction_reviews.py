"""ART-013 review scenes and contact sheets. Run from a fresh headless Blender."""
import json
import math
import os
from pathlib import Path
import subprocess
import sys

import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from build_construction_site import ATTACHMENT_AXES, HAT_OFFSETS, HAT_PITCH, ROOT, SPECS, Item, flat_material, mesh_parts, run_and_exit
sys.path.insert(0, str(ROOT.parent/"Animations/Own/scripts"))
from build_construction_anims import HAMMER, PLASTER, assign, hammer_grip, pose

PICS = ROOT/"review"


def collection_visible(root, visible):
    for obj in mesh_parts(root):
        obj.hide_render = not visible


def instance(source, name, matrix):
    root = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(root)
    root.matrix_world = matrix
    parents = {source: root}
    for obj in source.children_recursive:
        copy = obj.copy()
        bpy.context.collection.objects.link(copy)
        copy.parent = parents[obj.parent]
        copy.matrix_parent_inverse = Matrix.Identity(4)
        copy.matrix_basis = obj.matrix_basis.copy()
        copy.hide_render = False
        parents[obj] = copy
    return root


def transform(location=(0, 0, 0), azimuth=0):
    return Matrix.Translation(Vector(location)) @ Matrix.Rotation(math.radians(azimuth), 4, "Z")


def box(name, mat, location, size):
    b = Item(name)
    b.box(mat, location, size)
    return b.finish()


def render_setup(cycles):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES" if cycles else "BLENDER_WORKBENCH"
    scene.render.threads_mode = "FIXED"
    scene.render.threads = 2
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"
    scene.render.resolution_percentage = 100
    scene.world = scene.world or bpy.data.worlds.new("Review world")
    scene.world.color = (.19, .23, .28)
    camera = bpy.data.objects.new("Review Camera", bpy.data.cameras.new("Review Camera"))
    scene.collection.objects.link(camera)
    scene.camera = camera
    if cycles:
        scene.cycles.device = "CPU"
        scene.cycles.samples = 8
        scene.cycles.use_denoising = True
        scene.cycles.max_bounces = 4
        scene.view_settings.view_transform = "AgX"
        scene.world.use_nodes = True
        bg = scene.world.node_tree.nodes["Background"]
        bg.inputs["Color"].default_value = (.58, .69, .82, 1)
        bg.inputs["Strength"].default_value = .46
        sun = bpy.data.lights.new("Daylight", "SUN")
        sun.energy = 2.0
        sun.angle = math.radians(15)
        sun.color = (1, .91, .78)
        light = bpy.data.objects.new("Daylight", sun)
        scene.collection.objects.link(light)
        light.rotation_euler = Vector((.62, .42, -1)).to_track_quat("-Z", "Y").to_euler()
        for name, pos, size, power, color in [
            ("Soft Fill", (0, -4, 5), 4, 350, (.77, .87, 1)),
            ("Rim", (2.5, 4, 4), 3, 440, (1, .94, .84)),
        ]:
            area = bpy.data.lights.new(name, "AREA")
            area.energy, area.shape, area.size, area.color = power, "DISK", size, color
            light = bpy.data.objects.new(name, area)
            scene.collection.objects.link(light)
            light.location = pos
            light.rotation_euler = (-light.location).to_track_quat("-Z", "Y").to_euler()
    else:
        scene.display.shading.light = "STUDIO"
        scene.display.shading.color_type = "TEXTURE"
        scene.display.shading.show_shadows = True
        scene.display.shading.show_cavity = True
        scene.display.shading.background_type = "WORLD"
    return scene, camera


def aim(camera, direction, center, distance):
    axis = Vector(direction).normalized()
    camera.location = Vector(center)+distance*axis
    camera.rotation_euler = (-axis).to_track_quat("-Z", "Y").to_euler()


def still(scene, path, width, height):
    scene.render.resolution_x, scene.render.resolution_y = width, height
    scene.render.filepath = str(PICS/path)
    bpy.ops.render.render(write_still=True)


def ortho(scene, camera, label, roots, direction, width=512, height=440, padding=1.23):
    rotation = (-Vector(direction)).to_track_quat("-Z", "Y")
    inverse = rotation.inverted()
    bpy.context.view_layer.update()
    cloud = [inverse @ (obj.matrix_world @ v.co) for root in roots for obj in mesh_parts(root)
             for v in obj.data.vertices]
    low, high = [Vector([fn(p[i] for p in cloud) for i in range(3)]) for fn in (min, max)]
    framing = high-low
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = padding*max(framing.x, framing.y*width/height)
    aim(camera, direction, rotation @ ((high+low)/2), 5)
    still(scene, label+".png", width, height)


def staff(name):
    with bpy.data.libraries.load(str(ROOT.parent/"Characters"/f"{name}.blend")) as (src, dst):
        dst.objects = [name, name+"_Mesh"]
    rig, mesh = dst.objects
    for obj in dst.objects:
        bpy.context.collection.objects.link(obj)
    rig.animation_data_clear()
    for b in rig.pose.bones:
        b.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()
    return rig, mesh


def tree(obj):
    ev = obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
    mesh = ev.to_mesh()
    result = BVHTree.FromPolygons([ev.matrix_world @ v.co for v in mesh.vertices],
                                  [tuple(p.vertices) for p in mesh.polygons])
    ev.to_mesh_clear()
    return result


def wear_hat(source, rig, staff_name, label):
    head = rig.pose.bones["head"]
    offset = Matrix.Translation(Vector(HAT_OFFSETS[staff_name]))
    tilt = Matrix.Rotation(math.radians(HAT_PITCH[staff_name]), 4, "X")
    matrix = rig.matrix_world @ head.matrix @ offset @ tilt @ ATTACHMENT_AXES.inverted()
    return instance(source, label, matrix)


def tint_staff(mesh):
    material = mesh.data.materials[0]
    nodes, links = material.node_tree.nodes, material.node_tree.links
    shader = next(node for node in nodes if node.type == "BSDF_PRINCIPLED")
    base = shader.inputs["Base Color"]
    source = base.links[0].from_socket
    mask = nodes.new("ShaderNodeTexImage")
    mask.image = bpy.data.images.load(str(ROOT.parent/"Characters/export/Staff_A/Staff_A_ClothMask.png"))
    mask.image.colorspace_settings.name = "Non-Color"
    tint = nodes.new("ShaderNodeMixRGB")
    tint.blend_type = "MULTIPLY"
    tint.inputs[2].default_value = (1, .263, .004, 1)
    links.new(source, tint.inputs[1])
    links.new(mask.outputs["Color"], tint.inputs[0])
    links.new(tint.outputs["Color"], base)


def scene_props(group):
    bpy.ops.wm.open_mainfile(filepath=str(ROOT/"ConstructionSite.blend"))
    scene, cam = render_setup(True)
    roots = {name: bpy.data.objects[name] for name in SPECS}
    for root in roots.values():
        root.location = (0, 0, 0)
        collection_visible(root, False)
    studio = flat_material("Studio concrete", (.19, .23, .26), .81).name
    ground = box("Studio Ground", studio, (0, 0, -.047), (200, 200, .09))
    if group in {"all", "props", *SPECS}:
        for name, root in roots.items():
            if group in SPECS and group != name:
                continue
            collection_visible(root, True)
            for label, direction in (("front", (0, -1, 0)),
                                     ("three_quarter", (.65, -1, .62)), ("top", (0, 0, 1))):
                if name == "Hammer":
                    direction = {"front": (1, 0, 0), "three_quarter": (1, -.62, .62),
                                 "top": (0, 0, 1)}[label]
                collection_visible(ground, label != "front" and name not in {"HardHat", "Hammer"})
                ortho(scene, cam, f"{name}_{label}", [root], direction)
            collection_visible(root, False)
        if group in SPECS:
            return
        scaffold = roots["ScaffoldBay"]
        assembly = [instance(scaffold, f"Bay {x} {z}", transform((x, 0, z)))
                    for x in (-1, 1) for z in (0, 2)]
        collection_visible(ground, True)
        ortho(scene, cam, "ScaffoldBay_2x2", assembly, (.31, -1, .36), 900, 850)
        for root in assembly:
            collection_visible(root, False)

    if group == "props":
        return
    scaffold = roots["ScaffoldBay"]
    fit = {}
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = .57
    collection_visible(ground, False)
    if group in {"all", "fit"}:
        for name, nominal in HAT_OFFSETS.items():
            rig, mesh = staff(name)
            helmet = wear_hat(roots["HardHat"], rig, name, name+" helmet")
            bpy.context.view_layer.update()
            contacts = tree(mesh).overlap(tree(mesh_parts(helmet)[0]))
            fit[name] = dict(offset_xyz_m=nominal, pitch_deg=HAT_PITCH[name], scale=1,
                             helmet_body_triangle_pairs=len(contacts))
            for label, direction in (("front", (.10, -1, .10)), ("side", (1, -.08, .03)),
                                     ("rear", (.43, 1, .16))):
                aim(cam, direction, (0, -.038, rig.pose.bones["head"].head.z+.076), 2)
                still(scene, f"HardHat_{name}_{label}.png", 480, 480)
            mesh.hide_render = True
            collection_visible(helmet, False)
        report = PICS/"qa.json"
        data = json.loads(report.read_text())
        data.update(helmet_fit=fit, hard_hat_head_offsets_xyz_m=HAT_OFFSETS,
                    hard_hat_head_pitch_deg=HAT_PITCH)
        report.write_text(json.dumps(data, indent=2)+"\n")
        print("Helmet fit:", fit, flush=True)
        assert all(result["helmet_body_triangle_pairs"] == 0 for result in fit.values()), fit

    if group == "fit":
        return
    material = flat_material("Prepared slab", (.31, .29, .246), .88).name
    collection_visible(ground, True)
    box("Site slab 6 by 5", material, (0, 0, -.036), (6, 5, .072))
    wall = Item("Part-built masonry")
    palette = [flat_material("Masonry "+str(i), color, .86).name for i, color in enumerate(
        ((.46, .42, .35), (.40, .37, .31), (.49, .45, .38), (.43, .39, .33)))]
    for tier in range(8):
        for run, span in enumerate((5.045, 4)):
            cursor = -span/2
            column = 0
            while cursor < span/2-.01:
                length = min(span/2-cursor, .235 if tier % 2 and column == 0 else .474)
                center = cursor+length/2
                coordinates = (center+.4775, 1.6425) if run == 0 else (-2.1475, center-.255)
                size = (length-.005, .205) if run == 0 else (.205, length-.005)
                wall.box(palette[(tier*5+column*3+run)%4], (*coordinates, .100+tier*.200),
                         (*size, .198 if tier < 7 else .200))
                cursor += length
                column += 1
    wall.finish()
    for i, x in enumerate((-2, 0, 2)):
        instance(scaffold, "Back scaffold "+str(i), transform((x, 1.745, 0), 180))
    for i, y in enumerate((-1.255, .745)):
        instance(scaffold, "Side scaffold "+str(i), transform((-2.25, y, 0), -90))
    for i, x in enumerate((-2, 0, 2)):
        instance(roots["SiteBarrier"], "Site barrier "+str(i), transform((x, -2.302, 0)))
    for name, loc, angle in [
        ("BrickPallet", (-1.10, .45, 0), -11), ("CementMixer", (1.72, .79, 0), -25),
        ("Wheelbarrow", (.79, -.81, 0), 143), ("SiteSign", (-1.94, -1.32, 0), -12),
    ]:
        instance(roots[name], "Site "+name, transform(loc, angle))

    # Use the builder's exact target-space impact pose on Staff_A for the scene.
    rig, mesh = staff("Staff_A")
    pose(rig, HAMMER, .68)
    rig.matrix_world = transform((-.34, 1.04, 0), 180)
    bpy.context.view_layer.update()
    helmet = wear_hat(roots["HardHat"], rig, "Staff_A", "Builder helmet")
    bpy.context.view_layer.update()
    contacts = tree(mesh).overlap(tree(mesh_parts(helmet)[0]))
    print("Staff_A impact-pose helmet/body triangle pairs:", len(contacts), flush=True)
    report = PICS/"qa.json"
    data = json.loads(report.read_text())
    data["game_pose_helmet_body_triangle_pairs"] = len(contacts)
    report.write_text(json.dumps(data, indent=2)+"\n")
    tint_staff(mesh)
    hammer = rig.matrix_world @ rig.pose.bones["hand_r"].matrix @ hammer_grip(rig)
    instance(roots["Hammer"], "Builder hammer", hammer @ ATTACHMENT_AXES.inverted())
    cam.data.type = "PERSP"
    cam.data.lens = 43
    az, pitch = map(math.radians, (35, 40))
    aim(cam, (math.sin(az)*math.cos(pitch), -math.cos(az)*math.cos(pitch), math.sin(pitch)),
        (0, .05, .73), 12)
    scene.cycles.samples = 6
    scene.cycles.time_limit = 24
    still(scene, "ConstructionSite_Game_12m", 1200, 900)


CONTACTS = {
    HAMMER: (1, 9, 18, 27, 33, 45, 51, 72),
    PLASTER: (1, 13, 26, 38, 51, 64, 81, 103),
}


def clip_sheets():
    bpy.ops.wm.open_mainfile(filepath=str(ROOT.parent/"Animations/Own/ConstructionAnims.blend"))
    scene, camera = render_setup(False)
    rig = bpy.data.objects["Member_A"]
    with bpy.data.libraries.load(str(ROOT/"ConstructionSite.blend")) as (src, dst):
        dst.objects = ["Hammer_Metal", "Hammer_Wood"]
    tool = bpy.data.objects.new("Review hammer", None)
    scene.collection.objects.link(tool)
    for obj in dst.objects:
        scene.collection.objects.link(obj)
        obj.parent = tool
    grey = flat_material("Wall section", (.46, .44, .39)).name
    floor = flat_material("Floor", (.25, .285, .30)).name
    box("Review floor", floor, (0, 0, -.036), (3, 3, .07))
    wall = box("Wall face at -0.5 m", grey, (0, -.545, .927), (1.55, .090, 1.854))
    # Front cutaway retains edges in the wall plane so the performer stays visible.
    box("Section line", grey, (0, -.518, .007), (1.55, .036, .015))
    for x in (-.768, .768):
        box("Wall cut edge "+str(x), grey, (x, -.518, .928), (.015, .036, 1.855))
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = 2.52
    for name, frames in CONTACTS.items():
        assign(rig, bpy.data.actions[name])
        for view, direction in (("front", (.035, -1, .085)), ("side", (-1, -.035, .06))):
            collection_visible(wall, view == "side")
            aim(camera, direction, (0, -.177, .91), 5)
            for index, frame in enumerate(frames):
                scene.frame_set(frame)
                tool.matrix_world = (rig.matrix_world @ rig.pose.bones["hand_r"].matrix
                                     @ hammer_grip(rig) @ ATTACHMENT_AXES.inverted())
                collection_visible(tool, name == HAMMER)
                still(scene, f"{name}_{view}_{index:02}.png", 300, 354)
    compose()


def compose():
    composition = r"""
import json, sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
root = Path(sys.argv[1])
fontpath = '/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf'
heading = ImageFont.truetype(fontpath, 24)
caption = ImageFont.truetype(fontpath, 14)
for name, frames in json.loads(sys.argv[2]).items():
    image = Image.new("RGB", (2400, 839), (31, 35, 40))
    draw = ImageDraw.Draw(image)
    draw.text((19, 16), name.replace("_", " ")+"  •  25 fps  •  wall face 0.50 m from root",
              font=heading, fill="white")
    for row, view in enumerate(("front", "side")):
        for index, frame in enumerate(frames):
            top = 60+row*389
            image.paste(Image.open(root/f"{name}_{view}_{index:02}.png"), (index*300, top))
            draw.text((index*300+9, top+360), f"{view.upper()}  /  F{frame:02}  /  {(frame-1)/25:.2f} s",
                      font=caption, fill=(220, 226, 232))
    image.save(root/f"{name}_contact_sheet.png")
"""
    subprocess.run(["python3", "-c", composition, str(PICS), json.dumps(CONTACTS)], check=True)


def main():
    group = os.environ.get("TRAINORO_ART013_REVIEW", "all")
    assert group in {"all", "props", "fit", "game", "clips", *SPECS}, group
    if group != "clips":
        scene_props(group)
    if group in {"all", "clips"}:
        clip_sheets()


if __name__ == "__main__":
    run_and_exit(main)
