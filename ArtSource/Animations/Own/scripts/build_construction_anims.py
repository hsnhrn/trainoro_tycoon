"""ART-013 original task-space motion, baked on the ANIM-001 Member_A rig."""
import hashlib
import json
import math
from pathlib import Path
import sys

import bpy
from mathutils import Matrix, Quaternion, Vector

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from build_changing_anims import aim, assign, load_member, rotbone, solve

ART = Path(__file__).resolve().parents[3]
OUT = ART/"Animations/Own"
SITE = ART/"ConstructionSite"
sys.path.insert(0, str(SITE/"scripts"))
from build_construction_site import qa_check, run_and_exit

HAMMER = "TT_Build_Hammer"
PLASTER = "TT_Build_Plaster"

# Time, grip/wrist XYZ, hammer tilt (degrees), weight shift X and torso lean.
# Hammer keys accelerate into contact, recoil rapidly, then lift for the next blow.
SPEC = {
    HAMMER: (3.60, [
        (0.00, (-.212, -.257, 1.080), 11, -.009, 4),
        (.31, (-.218, -.230, 1.302), -38, -.014, 3),
        (.52, (-.195, -.310, 1.329), -28, -.016, 4),
        (.68, (-.105, -.357, 1.162), 21, .001, 8),
        (.76, (-.156, -.318, 1.185), 1, -.004, 6),
        (.98, (-.209, -.248, 1.298), -38, -.013, 3),
        (1.14, (-.184, -.309, 1.316), -28, -.014, 4),
        (1.28, (-.105, -.357, 1.171), 21, .005, 8),
        (1.38, (-.154, -.313, 1.188), 1, -.004, 6),
        (1.66, (-.228, -.232, 1.312), -42, -.017, 3),
        (1.82, (-.198, -.299, 1.319), -26, -.016, 5),
        (2.00, (-.105, -.357, 1.165), 21, .002, 8),
        (2.06, (-.157, -.310, 1.181), 5, -.005, 6),
        (2.33, (-.222, -.242, 1.094), 3, -.012, 4),
        (2.81, (-.222, -.245, 1.078), 8, -.008, 7),
        (3.22, (-.216, -.255, 1.080), 10, -.009, 5),
        (3.60, (-.212, -.257, 1.080), 11, -.009, 4),
    ]),
    PLASTER: (4.80, [
        (0.00, (-.255, -.352, .994), 0, -.021, 7),
        (.34, (-.322, -.353, 1.125), 0, -.025, 9),
        (.74, (-.320, -.365, 1.353), 0, -.028, 8),
        (1.16, (-.231, -.360, 1.590), 0, -.015, 8),
        (1.50, (-.106, -.342, 1.680), 0, .003, 9),
        (1.84, (.069, -.325, 1.513), 0, .023, 10),
        (2.20, (.157, -.303, 1.314), 0, .032, 11),
        (2.52, (.159, -.310, 1.119), 0, .032, 12),
        (2.86, (.062, -.355, .999), 0, .022, 11),
        (3.18, (-.084, -.367, 1.016), 0, .006, 9),
        (3.49, (-.213, -.363, 1.191), 0, -.008, 7),
        (3.82, (-.271, -.294, 1.166), 0, -.018, 6),
        (4.17, (-.284, -.257, 1.012), 0, -.023, 6),
        (4.47, (-.270, -.300, .971), 0, -.022, 6),
        (4.80, (-.255, -.352, .994), 0, -.021, 7),
    ]),
}
IMPACTS = (.68, 1.28, 2.00)
HANDS = ("hand_", "thumb_", "index_", "middle_", "ring_", "pinky_")


def sample(keys, time, smooth_arc):
    for index, (a, b) in enumerate(zip(keys, keys[1:])):
        if time <= b[0]+1e-8:
            u = min(1, max(0, (time-a[0])/(b[0]-a[0])))
            easing = u*u*(3-2*u)
            point = Vector(a[1]).lerp(Vector(b[1]), easing)
            if smooth_arc:
                before = Vector(keys[index-1 if index else -2][1])
                after = Vector(keys[index+2 if index+2 < len(keys) else 1][1])
                start, end = Vector(a[1]), Vector(b[1])
                point += .45*u*(1-u)*((1-u)*(end-before)-u*(after-start))
            return point, *(x+(y-x)*easing for x, y in zip(a[2:], b[2:]))
    return Vector(keys[-1][1]), *keys[-1][2:]


def basis(y, z):
    z = Vector(z).normalized()
    y = (Vector(y)-z*Vector(y).dot(z)).normalized()
    return Matrix((y.cross(z), y, z)).transposed()


def hammer_grip(rig):
    """Fixed power-grip contact frame in the right hand's bind space."""
    bones = rig.data.bones
    inv = bones["hand_r"].matrix_local.inverted()
    index, little, middle, thumb = [inv @ bones[name+"_01_r"].head_local
                                    for name in ("index", "pinky", "middle", "thumb")]
    fingers = middle.normalized()
    handle = (index-little+fingers*.018).normalized()
    palm = fingers.cross(handle).normalized()
    tip = inv @ bones["thumb_03_r"].tail_local
    if palm.dot(tip) < 0:
        palm.negate()
    matrix = basis(fingers, handle).to_4x4()
    matrix.translation = middle*.72 + handle*.006 + palm*.021
    return matrix


def turn_hand(rig, side, fingers, palm_normal):
    hand = rig.pose.bones["hand_"+side]
    local = hand.bone.matrix_local.inverted()
    middle = local @ rig.data.bones["middle_01_"+side].head_local
    index = local @ rig.data.bones["index_01_"+side].head_local
    little = local @ rig.data.bones["pinky_01_"+side].head_local
    across = (index-little).normalized()
    palm = middle.cross(across).normalized()
    if palm.dot(local @ rig.data.bones["thumb_03_"+side].tail_local) < 0:
        palm.negate()
    pose = (basis(fingers, palm_normal) @ basis(middle, palm).inverted()).to_4x4()
    pose.translation = hand.head
    hand.matrix = pose
    bpy.context.view_layer.update()


def curl(rig, side, amount):
    for finger in ("index", "middle", "ring", "pinky"):
        for i, angle in enumerate((38, 67, 45), 1):
            rig.pose.bones[f"{finger}_0{i}_{side}"].rotation_quaternion = Quaternion(
                (1, 0, 0), math.radians(angle*amount))
    if amount > .75:
        rig.pose.bones[f"thumb_02_{side}"].rotation_quaternion = Quaternion((1, 0, 0), .30)
        rig.pose.bones[f"thumb_03_{side}"].rotation_quaternion = Quaternion((1, 0, 0), .37)


def pose(rig, name, time):
    hammering = name == HAMMER
    duration, keys = SPEC[name]
    target, angle, shift, lean = sample(keys, time, not hammering)
    u = time/duration
    for bone in rig.pose.bones:
        bone.matrix_basis = Matrix.Identity(4)
        bone.rotation_mode = "QUATERNION"
    bpy.context.view_layer.update()

    pelvis = rig.pose.bones["pelvis"]
    rest = pelvis.bone.matrix_local.copy()
    rest.translation += Vector((shift, -.010, -.017))
    pelvis.matrix = rest
    bpy.context.view_layer.update()
    turn = (4*math.sin(math.tau*u) if hammering else -9*math.sin(math.tau*(u-.12)))
    for bone, fraction in (("spine_01", .36), ("spine_02", .68), ("spine_03", 1),
                           ("clavicle_l", 1), ("clavicle_r", 1)):
        rotbone(rig, bone, Quaternion((0, 0, 1), math.radians(turn*fraction))
                @ Quaternion((1, 0, 0), math.radians(lean*fraction)))
    inspect = 10*math.exp(-((time-2.85)/.32)**2) if hammering and 2.2 < time < 3.45 else 0
    rotbone(rig, "neck_01", Quaternion((1, 0, 0), math.radians(2+inspect*.4)))
    head_yaw = -7 if hammering else -17*math.sin(math.tau*(u-.07))
    rotbone(rig, "head", Quaternion((0, 0, 1), math.radians(head_yaw))
            @ Quaternion((1, 0, 0), math.radians(4+inspect)))

    for side in ("l", "r"):
        ankle = rig.data.bones["foot_"+side].head_local.copy()
        ankle.y += -.049 if side == "l" else .049
        solve(rig, "thigh_"+side, "calf_"+side, ankle, (0, -1, .06))
        rotbone(rig, "foot_"+side, Quaternion())
        rotbone(rig, "ball_"+side, Quaternion())

    if hammering:
        left = (-.003+.009*math.sin(math.tau*u), -.408, 1.225+.008*math.sin(math.tau*u))
        left_fingers, left_palm = (-.43, -.76, .53), (0, -1, -.36)
        pitch = math.radians(angle)
        tool = basis((0, -math.cos(pitch), -math.sin(pitch)),
                     (0, -math.sin(pitch), math.cos(pitch))).to_4x4()
        tool.translation = target
        hand_goal = tool @ hammer_grip(rig).inverted()
        right = hand_goal.translation
    else:
        left = (.181+shift*.50, -.192, .990+shift*.28)
        left_fingers, left_palm = (-.58, -.81, .10), (0, 0, 1)
        target.y -= .044
        right = target
    solve(rig, "upperarm_l", "lowerarm_l", left, (.84, .30, -.78))
    turn_hand(rig, "l", left_fingers, left_palm)
    curl(rig, "l", .12 if hammering else .26)
    solve(rig, "upperarm_r", "lowerarm_r", right, (-.82, .35, -.60))
    if hammering:
        hand = rig.pose.bones["hand_r"]
        hand_goal.translation = hand.head
        hand.matrix = hand_goal
        bpy.context.view_layer.update()
        curl(rig, "r", 1)
    else:
        sweep = math.sin(math.tau*(u-.03))
        turn_hand(rig, "r", (.60*sweep, -.67, .59), (0, -1, -.15))
        curl(rig, "r", .22)
    bpy.context.view_layer.update()


def clip_checks(rig, mesh, action, end):
    scene = bpy.context.scene
    assign(rig, action)
    hand_mask = [sum(w.weight for w in v.groups if mesh.vertex_groups[w.group].name.startswith(HANDS)) > .5
                 for v in mesh.data.vertices]
    tracks = {name: [] for name in ("Root", "foot_l", "foot_r")}
    hand_reach, body_reach, wrist_heights, hand_heights, hammer_face = [], [], [], [], []
    endpoints = []
    for frame in range(1, end+1):
        scene.frame_set(frame)
        for key in tracks:
            tracks[key].append((rig.matrix_world @ rig.pose.bones[key].head).copy())
        if frame in (1, end):
            endpoints.append({b.name: b.matrix.copy() for b in rig.pose.bones})
        for b in rig.pose.bones:
            if b.name.startswith(HANDS):
                hand_reach.extend((-b.head.y, -b.tail.y))
                if b.name.endswith("_r"):
                    hand_heights.extend((b.head.z, b.tail.z))
        wrist_heights.append(rig.pose.bones["hand_r"].head.z)
        ev = mesh.evaluated_get(bpy.context.evaluated_depsgraph_get())
        evaluated = ev.to_mesh()
        for v, is_hand in zip(evaluated.vertices, hand_mask):
            (hand_reach if is_hand else body_reach).append(-(ev.matrix_world @ v.co).y)
        ev.to_mesh_clear()
        if action.name == HAMMER and frame in [round(t*25)+1 for t in IMPACTS]:
            hit = rig.pose.bones["hand_r"].matrix @ hammer_grip(rig) @ Vector((0, .073, .2095))
            hammer_face.append(dict(frame=frame, xyz_m=list(hit), wall_clearance_m=.5+hit.y))
    return dict(frames=[1, end], seconds=(end-1)/25, fps=25,
                root_drift_m=max((p-tracks["Root"][0]).length for p in tracks["Root"]),
                foot_drift_m={k: max((p-q).length for p in v for q in v)
                              for k, v in tracks.items() if k != "Root"},
                seam_rotation_deg=max(math.degrees(a.to_quaternion().rotation_difference(
                    endpoints[1][name].to_quaternion()).angle) for name, a in endpoints[0].items()),
                seam_position_m=max((a.translation-endpoints[1][name].translation).length
                                    for name, a in endpoints[0].items()),
                max_hand_forward_m=max(hand_reach), max_nonhand_forward_m=max(body_reach),
                right_wrist_height_m=[min(wrist_heights), max(wrist_heights)],
                right_hand_bone_height_m=[min(hand_heights), max(hand_heights)],
                hammer_face_contacts=hammer_face)


def export(rig, name, end):
    scene = bpy.context.scene
    assign(rig, bpy.data.actions[name])
    scene.name = name
    scene.frame_start, scene.frame_end = 1, end
    scene.frame_set(1)
    bpy.ops.object.select_all(action="DESELECT")
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    path = OUT/"export"/f"Member_A@{name}.fbx"
    bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, object_types={"ARMATURE"},
                            apply_scale_options="FBX_SCALE_ALL", bake_space_transform=False,
                            axis_forward="-Z", axis_up="Y", add_leaf_bones=False,
                            use_armature_deform_only=True, armature_nodetype="NULL",
                            bake_anim=True, bake_anim_use_all_actions=False,
                            bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
                            bake_anim_simplify_factor=0, bake_anim_step=1)
    return path


def verify_fbx(paths, report):
    hierarchy = None
    for name, path in paths.items():
        bpy.ops.wm.read_homefile(use_empty=True)
        bpy.context.scene.render.fps = 25
        bpy.ops.import_scene.fbx(filepath=str(path), use_anim=True)
        scene = bpy.context.scene
        rig = next(obj for obj in scene.objects if obj.type == "ARMATURE")
        bones = {b.name: b.parent.name if b.parent else None for b in rig.data.bones}
        if hierarchy is None:
            hierarchy = bones
            continue
        assert bones == hierarchy and len(bones) == 53 and len(bpy.data.actions) == 1
        assert not any(obj.type == "MESH" for obj in scene.objects)
        action = bpy.data.actions[0]
        assert action.name.endswith(name), action.name
        assign(rig, action)
        first, last = map(round, action.frame_range)
        assert scene.render.fps == 25 and last-first == round(SPEC[name][0]*25)
        feet = {key: [] for key in ("Root", "foot_l", "foot_r")}
        endpoint = []
        reach = 0
        for frame in range(first, last+1):
            scene.frame_set(frame)
            for key, positions in feet.items():
                positions.append(rig.matrix_world @ rig.pose.bones[key].head)
            for b in rig.pose.bones:
                if b.name.startswith(HANDS):
                    reach = max(reach, -(rig.matrix_world @ b.head).y, -(rig.matrix_world @ b.tail).y)
            if frame in (first, last):
                endpoint.append([b.matrix.to_quaternion() for b in rig.pose.bones])
        drift = {key: max((p-q).length for p in v for q in v) for key, v in feet.items()}
        seam = max(math.degrees(q.rotation_difference(r).angle) for q, r in zip(*endpoint))
        assert drift["Root"] < 1e-5 and max(drift.values()) < .01 and seam < 1 and reach <= .55
        report[name]["fbx"] = dict(bones=len(bones), hierarchy_matches_rally=True, fps=scene.render.fps,
                                   action=action.name, action_count=1, frames=[first, last],
                                   drift_m=drift, seam_rotation_deg=seam, max_hand_bone_forward_m=reach,
                                   bytes=path.stat().st_size)


def main():
    rig, mesh = load_member()
    scene = bpy.context.scene
    scene.render.fps = 25
    scene.unit_settings.system = "METRIC"
    results = {}
    paths = {"rally": ART.parent/"Assets/Trainoro/Art/Animations/Own/Member_A@TT_Rally_Forehand.fbx"}
    source = ART/"Characters/Member_A.blend"
    hashes = {p: hashlib.sha256(p.read_bytes()).hexdigest() for p in (source, paths["rally"])}
    bpy.context.scene.frame_set(1)
    mesh_qa = qa_check.run(objects=[mesh.name], profile="game", no_modifiers=True)
    for name, (duration, _) in SPEC.items():
        action = bpy.data.actions.new(name)
        action.use_fake_user = True
        action.use_cyclic = True
        assign(rig, action)
        end = 1+round(duration*25)
        for frame in range(1, end+1):
            scene.frame_set(frame)
            pose(rig, name, (frame-1)/25)
            for b in rig.pose.bones:
                for channel in ("location", "rotation_quaternion", "scale"):
                    b.keyframe_insert(data_path=channel, frame=frame, group=b.name)
        for layer in action.layers:
            for strip in layer.strips:
                for bag in strip.channelbags:
                    for curve in bag.fcurves:
                        for key in curve.keyframe_points:
                            key.interpolation = "LINEAR"
        results[name] = clip_checks(rig, mesh, action, end)
        print(name, results[name], flush=True)
        paths[name] = export(rig, name, end)
    assign(rig, bpy.data.actions[HAMMER])
    scene.frame_end = 91
    scene.frame_set(1)
    bpy.context.preferences.filepaths.save_version = 0
    blend = OUT/"ConstructionAnims.blend"
    bpy.ops.wm.save_as_mainfile(filepath=str(blend))
    verify_fbx(paths, results)
    assert all(hashlib.sha256(p.read_bytes()).hexdigest() == existing for p, existing in hashes.items())
    report = SITE/"review/qa.json"
    combined = json.loads(report.read_text())
    combined.update(clips=results, animation_source_bytes=blend.stat().st_size,
                    reference_sha256={str(p.relative_to(ART.parent)): h for p, h in hashes.items()},
                    member_review_body_qa=mesh_qa)
    report.write_text(json.dumps(combined, indent=2)+"\n")
    for result in results.values():
        assert (result["max_hand_forward_m"] <= .55 and result["max_nonhand_forward_m"] <= .5
                and max(result["foot_drift_m"].values()) < .01 and result["root_drift_m"] < 1e-5
                and result["seam_rotation_deg"] < 1), result


if __name__ == "__main__":
    run_and_exit(main)
