"""Render maintenance uniforms and read UAL1 only for the kneeling review."""
import argparse
import json
import os
import traceback
import sys
import tempfile
from pathlib import Path

import bpy
import numpy as np
from mathutils import Quaternion, Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, str(Path(__file__).resolve().parent))
from render_sportswear import ROOT, read_png, reset, setup, shot, write_png
from check_cloth_hair import pose_ual

STAFF = ("Staff_A", "Staff_B")
LINEUP = (*STAFF, "Member_B", "Coach_B")
REVIEW = ROOT / "review"


def kneeling_sample():
    src = ROOT.parents[1] / "Assets/Trainoro/Art/Animations/UAL1/UAL1_Standard.fbx"
    bpy.ops.import_scene.fbx(filepath=str(src))
    rig = next(obj for obj in bpy.context.scene.objects if obj.type == "ARMATURE")
    action = next(a for a in bpy.data.actions if a.name.endswith("|Fixing_Kneeling"))
    rig.animation_data_create()
    rig.animation_data.action = action
    rig.animation_data.action_slot = action.slots[0]
    start, end = action.frame_range
    candidates = []
    for frame in range(round(start + .22*(end-start)), round(start + .80*(end-start)) + 1):
        bpy.context.scene.frame_set(frame)
        knees = [rig.pose.bones["calf_"+side].head.z for side in "lr"]
        hand = rig.pose.bones["hand_r"].head
        hip = rig.pose.bones["pelvis"].head
        reach = hand.z - hip.z + .55*(hip.y - hand.y)
        score = reach - 3*min(knees)
        candidates.append((score, frame))
    frame = max(candidates)[1]
    bpy.context.scene.frame_set(frame)
    bpy.context.view_layer.update()
    return {
        "clip": action.name, "frame": frame, "source": str(src.relative_to(ROOT.parents[1])),
        "bones": {
            b.name: {"head": list(b.head), "tail": list(b.tail),
                     "rest": [list(row) for row in b.bone.matrix_local],
                     "pose": [list(row) for row in b.matrix]}
            for b in rig.pose.bones
        }
    }


def append_character(name):
    with bpy.data.libraries.load(str(ROOT / (name + ".blend")), link=False) as (_, dst):
        dst.objects = [name, name + "_Mesh"]
    rig, mesh = dst.objects
    for obj in dst.objects:
        bpy.context.collection.objects.link(obj)
        obj.hide_set(False)
        obj.hide_render = False
    reset(rig)
    return rig, mesh


def set_review_image(mesh, path):
    material = mesh.data.materials[0].copy()
    mesh.data.materials[0] = material
    image_node = next(n for n in material.node_tree.nodes if n.type == "TEX_IMAGE")
    image_node.image = bpy.data.images.load(str(path), check_existing=False)


def review_material(mesh, name, scratch, *, sport_kit=False):
    """Apply the role colours with the exported top mask for the review renders."""
    folder = ROOT / "export" / name
    atlas_file, mask_file = ("Outfits", "OutfitsMask") if sport_kit else ("Atlas", "ClothMask")
    atlas = read_png(folder / f"{name}_{atlas_file}.png")
    mask = read_png(folder / f"{name}_{mask_file}.png").reshape(1024, 1024, -1) / 255.
    hue = np.array([207, 42, 37] if name == "Coach_B" else [255, 140, 13])
    rgb = atlas[:, :, :3].astype(float)
    value = rgb.max(axis=2, keepdims=True) / 255.
    rgb = rgb * (1.-mask[..., :1]) + value * hue * mask[..., :1]
    if sport_kit:
        accent = mask[..., 1:2]
        rgb = rgb * (1.-accent) + value * np.array([53, 56, 61]) * accent
    atlas[:, :, :3] = np.rint(rgb)
    preview = scratch / (name + ".png")
    write_png(preview, atlas)
    set_review_image(mesh, preview)


def evaluate(mesh):
    obj = mesh.evaluated_get(bpy.context.evaluated_depsgraph_get())
    evaluated = obj.to_mesh()
    verts = [obj.matrix_world @ v.co for v in evaluated.vertices]
    obj.to_mesh_clear()
    return verts


def walk_contact(rig):
    """Author a walking contact still with opposing arm and leg swing."""
    reset(rig)
    directions = {
        "thigh_l": (.075, -.43, -.90), "calf_l": (.02, -.09, -.99),
        "thigh_r": (-.055, .39, -.92), "calf_r": (-.02, .44, -.90),
        "foot_l": (0, -.99, -.08), "foot_r": (-.03, -.73, -.68),
        "ball_l": (0, -1, 0), "ball_r": (-.03, -1, -.02),
        "upperarm_l": (.25, .31, -.92), "lowerarm_l": (.10, .10, -.99),
        "upperarm_r": (-.29, -.36, -.88), "lowerarm_r": (-.10, -.68, -.73),
        "hand_l": (.05, .02, -.99), "hand_r": (-.03, -.66, -.75),
    }
    for bone in rig.pose.bones:
        rest = bone.bone.matrix_local
        if bone.name in ("pelvis", "spine_03"):
            twist = Quaternion((0, 0, 1), .11 if bone.name == "pelvis" else -.07)
            orientation = twist @ rest.to_quaternion()
        elif bone.name in directions:
            axis = (bone.bone.tail_local - bone.bone.head_local).normalized()
            direction = Vector(directions[bone.name]).normalized()
            orientation = axis.rotation_difference(direction) @ rest.to_quaternion()
        else:
            continue
        matrix = orientation.to_matrix().to_4x4()
        matrix.translation = bone.parent.matrix @ bone.parent.bone.matrix_local.inverted() @ rest.translation
        bone.matrix = matrix
        bpy.context.view_layer.update()
    return {"clip": "Authored walk contact", "frame": None}


def garment_check(mesh, positions):
    """Count surviving lower-body skin and any of its intersections with workwear."""
    data = mesh.data
    data.calc_loop_triangles()
    uv = data.uv_layers.active.data
    skin, clothes, boots, top = [], [], [], []
    lower_groups = {g.index for g in mesh.vertex_groups
                    if g.name == "pelvis" or g.name.startswith(("thigh_", "calf_", "foot_", "ball_"))}
    lower_ids = {v.index for v in data.vertices if
                 sum(g.weight for g in v.groups if g.group in lower_groups) > .5}
    for tri in data.loop_triangles:
        u, v = sum((uv[i].uv for i in tri.loops), Vector((0, 0))) / 3.
        ids = tuple(tri.vertices)
        if u < .5 and v > .5 and any(i in lower_ids for i in ids):
            skin.append(ids)
        if u > .5 and v < .25:
            clothes.append(ids)
        if .5 < u < .75 and .25 < v < .5:
            boots.append(ids)
        if u > .5 and v > .5:
            top.append(ids)

    def tree(tris):
        return BVHTree.FromPolygons(positions, tris, all_triangles=True)

    cloth = tree(clothes + boots)
    hits = tree(skin).overlap(cloth) if skin else []
    # Count shell contacts separately from skin tests. Fabric hems overlap the
    # boot shafts and the shirt overlaps the trousers at the waistband.
    return {
        "skin_triangles_with_lower_body_weights": len(skin),
        "lower_skin_workwear_intersection_pairs": len(hits),
        "trouser_boot_contact_pairs": len(tree(clothes).overlap(tree(boots))),
        "trouser_top_contact_pairs": len(tree(clothes).overlap(tree(top)))
    }


def plane():
    data = bpy.data.meshes.new("Studio floor")
    data.from_pydata([(-100,-100,-.002), (100,-100,-.002), (100,100,-.002), (-100,100,-.002)],
                     [], [(0,1,2,3)])
    floor = bpy.data.objects.new(data.name, data)
    bpy.context.collection.objects.link(floor)
    material = bpy.data.materials.new("Studio grey")
    material.diffuse_color = (.14, .16, .18, 1)
    data.materials.append(material)


def assemble(files, name, rows):
    images = [read_png(path) for path in files]
    row = len(images) // rows
    write_png(REVIEW / name, np.concatenate([
        np.concatenate(images[i:i+row], axis=1) for i in range(0, len(images), row)
    ], axis=0))


def render_character(name, poses, scratch):
    rig, mesh = append_character(name)
    sc, cam = setup()
    plane()
    h = mesh.dimensions.z
    sc.render.resolution_x = 470
    sc.render.resolution_y = 600
    sc.cycles.samples = 12
    sc.view_settings.exposure = -.28
    target = (0, 0, h*.49)

    def picture(file, camera, focus, scale):
        # The shared shot helper resolves absolute temporary paths directly.
        path = scratch / (name + "_" + file + ".png")
        shot(sc, cam, path, camera, focus, scale)
        return path

    angles = [
        ("front", (0, -6, h*.63)), ("side", (-6, 0, h*.64)),
        ("back", (0, 6, h*.63)), ("three_quarter", (-4, -6, h*.85))
    ]
    files = [picture(label, camera, target, h*1.14) for label, camera in angles]
    assemble(files, name + "_sheet.png", rows=2)

    review_material(mesh, name, scratch)
    start = rig.location.copy()
    report, files = {}, []
    for label, source in poses.items():
        rig.location = start
        if label == "kneeling":
            pose_ual(rig, source)
        else:
            source = walk_contact(rig)
        positions = evaluate(mesh)
        rig.location.z -= min(v.z for v in positions)
        bpy.context.view_layer.update()
        positions = evaluate(mesh)
        report[label] = {
            "clip": source["clip"], "frame": source["frame"],
            "knee_joint_z_m": {side: (rig.matrix_world @ rig.pose.bones["calf_"+side].head).z
                               for side in "lr"},
            **garment_check(mesh, positions)
        }
        posed_height = max(p.z for p in positions)
        cameras = [(-3.2, -5, posed_height*.70)]
        if label == "kneeling":
            cameras.append((4.8, 2.8, posed_height*.70))
        for index, offset in enumerate(cameras):
            direction = Vector(offset)
            orientation = (-direction).to_track_quat('-Z', 'Y')
            projected = [orientation.inverted() @ v for v in positions]
            low = Vector(tuple(min(v[i] for v in projected) for i in range(3)))
            high = Vector(tuple(max(v[i] for v in projected) for i in range(3)))
            focus = orientation @ ((high+low)*.5)
            span = high-low
            scale = max(span.y, span.x * sc.render.resolution_y / sc.render.resolution_x)*1.15
            files.append(picture(f"{label}_{index}", focus+direction*2, focus, scale))
    assemble(files, name + "_poses.png", rows=1)
    (REVIEW / (name + "_workwear_poses.json")).write_text(json.dumps(report, indent=2) + "\n")
    for obj in list(bpy.context.scene.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    bpy.data.orphans_purge(do_recursive=True)
    return report


def render_lineup(scratch):
    for index, name in enumerate(LINEUP):
        if name in STAFF:
            rig, mesh = append_character(name)
        else:
            before = set(bpy.context.scene.objects)
            bpy.ops.import_scene.fbx(filepath=str(ROOT / "export" / name / (name + ".fbx")))
            imported = set(bpy.context.scene.objects) - before
            rig = next(obj for obj in imported if obj.type == "ARMATURE")
            reset(rig)
            if name == "Member_B":
                body = next(obj for obj in imported if obj.type == "MESH" and obj.name == name+"_Body")
                mesh = next(obj for obj in imported if obj.type == "MESH" and obj.name == name+"_Outfit_Sport1")
                for obj in imported:
                    if obj.type == "MESH" and obj not in (body, mesh):
                        obj.hide_render = True
                set_review_image(body, ROOT / "export" / name / (name+"_Atlas.png"))
            else:
                mesh = next(obj for obj in imported if obj.type == "MESH")
        rig.location.x = (index-1.5)*1.15
        review_material(mesh, name, scratch, sport_kit=name == "Member_B")
    sc, cam = setup()
    plane()
    sc.render.resolution_x = 1560
    sc.render.resolution_y = 760
    sc.cycles.samples = 20
    sc.view_settings.exposure = -.28
    shot(sc, cam, "Maintenance_lineup_tinted.png", (0, -9, 2.1), (0, 0, .88), 4.82)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--names", nargs="+", choices=STAFF, default=STAFF)
    parser.add_argument("--lineup", action="store_true")
    args = parser.parse_args(sys.argv[sys.argv.index("--")+1:])
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    with tempfile.TemporaryDirectory(prefix="render_", dir=ROOT / "work/char007") as temp:
        scratch = Path(temp)
        if args.lineup:
            render_lineup(scratch)
            return {"lineup_left_to_right": LINEUP}
        kneeling = kneeling_sample()
        for obj in list(bpy.context.scene.objects):
            bpy.data.objects.remove(obj, do_unlink=True)
        bpy.data.orphans_purge(do_recursive=True)
        poses = {"kneeling": kneeling, "walk": None}
        return {name: render_character(name, poses, scratch) for name in args.names}


if __name__ == "__main__":
    try:
        print("@@JSON@@" + json.dumps(main()), flush=True)
    except Exception:
        traceback.print_exc()
        sys.stderr.flush()
        os._exit(1)
    sys.stderr.flush()
    os._exit(0)
