"""ANIM-002. Run Blender headless with -P this script; use -- --render for sheets."""
import hashlib
import json
import math
from pathlib import Path
import subprocess
import sys
import tempfile

import bpy
import numpy as np
from mathutils import Matrix, Vector, Quaternion

sys.dont_write_bytecode = True
OUT = Path(__file__).resolve().parents[1]
ART = OUT.parents[1]
sys.path.insert(0, str(OUT / "scripts"))
from build_changing_anims import assign, box_intersections

sys.path.insert(0, str(ART / "RoomFurniture/scripts"))
from build_furniture import run_and_exit

QA = Path.home() / ".claude/plugins/cache/blender-agent-skills/blender-agent-skills/1.1.0/skills/blender-asset-qa/scripts"
SOURCE = ART / "Characters/Member_A.blend"
BAT = ART / "Equipment/TableTennisBat.blend"
FOREHAND = "TT_Rally_Forehand"
REFERENCE = ART.parent / f"Assets/Trainoro/Art/Animations/Own/Member_A@{FOREHAND}.fbx"
BACKHAND, SMASH, SERVE, IDLE = "TT_Rally_Backhand", "TT_Rally_Smash", "TT_Serve", "TT_Ready_Idle"
REVIEW = OUT / "review/ANIM-002"
BLEND = OUT / "RallyAnims.blend"
FPS = 25
# Frame 22 is the nearest authored sample to CharacterKit.contactTime = 0.53.
CONTACT = {FOREHAND: 22, BACKHAND: 22, SMASH: 22, SERVE: 35}
RELEASE = 24
END = {BACKHAND: 41, SMASH: 41, SERVE: 56, IDLE: 61}
EDGE = .46
BAT_CENTRE = Vector((0, 0, .1275))
DIGITS = ("thumb", "index", "middle", "ring", "pinky")
SPINE = ("pelvis", "spine_01", "spine_02", "spine_03", "clavicle_l", "clavicle_r", "neck_01", "head")

# Frame, wrist XYZ, blade long axis, red face normal, hip shift X/Z, trunk yaw/lean.
# World axes on this rig: -X right, -Y towards the table, Z up.
STROKES = {
    BACKHAND: [
        (7, (.020, -.326, .996), (.80, -.08, .35), (0, 1, .10), .014, -.010, 6, 2),
        (15, (.141, -.302, .978), (.83, -.30, .30), (0, 1, .12), .035, -.022, 14, 5),
        (19, (.097, -.400, 1.014), (.90, -.12, .43), (0, 1, .09), .022, -.016, 9, 6),
        (22, (.001, -.487, 1.096), (.87, -.08, .54), (0, 1, .14), -.013, -.004, -4, 6),
        (26, (-.196, -.412, 1.227), (.57, -.17, .81), (.44, 1, .18), -.037, .017, -13, 3),
        (30, (-.227, -.332, 1.207), (.40, .12, .91), (.34, 1, .18), -.026, .011, -9, 0),
        (36, (-.157, -.320, 1.065), (.28, -.24, .93), (.35, .9, .18), -.008, .001, -2, 0),
    ],
    SMASH: [
        (7, (-.265, -.205, 1.205), (-.50, -.12, .86), (-.27, -1, .06), -.025, .017, 9, -2),
        (13, (-.336, .026, 1.458), (-.51, .20, .84), (-.14, -1, .06), -.045, .040, 24, -6),
        (17, (-.374, .016, 1.488), (-.49, .24, .85), (-.22, -1, .10), -.039, .048, 20, -4),
        (20, (-.337, -.206, 1.483), (-.30, -.03, .95), (-.14, -1, -.12), -.026, .052, 6, 1),
        (22, (-.267, -.427, 1.413), (-.37, -.08, .93), (-.16, -1, -.24), -.006, .044, -8, 8),
        (25, (-.087, -.486, 1.263), (-.20, -.46, .86), (-.45, -1, -.10), .030, .018, -25, 12),
        (29, (.139, -.370, 1.119), (.52, -.65, .56), (-.84, -.32, .20), .041, -.016, -28, 12),
        (34, (.047, -.333, 1.068), (.72, -.19, .65), (-.56, -.38, .20), .022, -.010, -14, 5),
        (38, (-.083, -.331, 1.047), (.40, -.05, .91), (-.44, .42, .20), .004, -.003, -3, 0),
    ],
    SERVE: [
        (8, (-.213, -.261, 1.003), (-.50, -.20, .84), (-.20, -1, .11), -.014, -.022, 6, 5),
        (14, (-.285, -.130, 1.019), (-.62, .05, .79), (-.25, -1, .18), -.024, -.036, 13, 7),
        (20, (-.309, -.047, 1.050), (-.55, .12, .82), (-.15, -1, .19), -.031, -.032, 18, 5),
        (28, (-.316, -.086, .991), (-.65, -.26, .71), (-.19, -1, .14), -.033, -.047, 18, 8),
        (32, (-.270, -.242, .988), (-.59, -.19, .79), (-.16, -1, .06), -.023, -.038, 9, 9),
        (35, (-.085, -.376, 1.000), (-.45, -.22, .86), (-.28, -1, -.08), -.006, -.026, -4, 9),
        (39, (.040, -.416, 1.066), (.22, -.53, .82), (-.63, -.65, -.14), .025, -.013, -19, 7),
        (43, (.125, -.310, 1.126), (.56, -.12, .82), (-.75, -.27, .02), .027, -.010, -19, 4),
        (50, (-.086, -.304, 1.063), (.34, -.12, .93), (-.43, .28, .10), .006, -.002, -5, 1),
    ],
}
# Serve presentation, release, brief rise of the hand, clear the striking lane, recover.
SERVE_LEFT = [
    (7, (.128, -.355, .912)), (13, (.041, -.348, .920)), (16, (.023, -.355, .944)),
    (20, (-.084, -.359, .945)), (24, (-.113, -.379, 1.088)), (26, (-.096, -.372, 1.148)), (29, (.159, -.282, 1.044)),
    (32, (.233, -.243, .997)), (40, (.221, -.278, 1.010)), (48, (.181, -.345, 1.065)),
]


def load():
    bpy.ops.wm.read_homefile(use_empty=True)
    with bpy.data.libraries.load(str(SOURCE), link=False) as (src, dst):
        dst.objects = ["Member_A", "Member_A_Mesh"]
        dst.actions = [FOREHAND]
    for obj in dst.objects:
        bpy.context.collection.objects.link(obj)
    rig, mesh = dst.objects
    scene = bpy.context.scene
    scene.render.fps = FPS
    assign(rig, dst.actions[0])
    scene.frame_set(1)
    update()
    return rig, mesh, dst.actions[0]


def bat_mesh():
    with bpy.data.libraries.load(str(BAT), link=False) as (src, dst):
        dst.objects = ["TableTennisBat_Bat"]
    obj = dst.objects[0]
    bpy.context.collection.objects.link(obj)
    obj.parent = None
    obj.matrix_world = Matrix.Identity(4)
    return obj


def axes(long_axis, red_face):
    z = Vector(long_axis).normalized()
    face = Vector(red_face)
    y = -(face - z * face.dot(z)).normalized()
    return Matrix((y.cross(z), y, z)).transposed().to_4x4()


def hand_anatomy(rig, side):
    bones = rig.data.bones
    inv = bones["hand_" + side].matrix_local.inverted()
    index, little, middle, thumb, thumb_tip = (
        inv @ bones[n + "_" + side].head_local
        for n in ("index_01", "pinky_01", "middle_01", "thumb_01", "thumb_03")
    )
    fingers = middle.normalized()
    across = index - little
    across = (across - fingers * across.dot(fingers)).normalized()
    palm = fingers.cross(across).normalized()
    if palm.dot(thumb_tip) < 0:
        palm.negate()
    return fingers, across, palm, index, middle, thumb


def bat_grip(rig):
    fingers, across, palm, index, _, thumb = hand_anatomy(rig, "r")
    angle = math.radians(50)
    handle = math.cos(angle) * fingers + math.sin(angle) * across
    grip = axes(handle, palm)
    grip.translation = (thumb + index) * .5 + palm * .026 - handle * .05 + fingers * .025
    return grip


def held_bat(rig, grip):
    return rig.pose.bones["hand_r"].matrix @ grip


def palm_point(rig):
    _, _, normal, _, middle, _ = hand_anatomy(rig, "l")
    return rig.pose.bones["hand_l"].matrix @ (middle * .67 + normal * .014)


def clamp(value):
    return max(0., min(1., value))


def smooth(value):
    u = clamp(value)
    return u*u*(3-2*u)


def spline(keys, frame):
    """Cubic Hermite through authored samples with zero velocity at the two ends."""
    for i, ((start, a), (end, b)) in enumerate(zip(keys, keys[1:])):
        if frame <= end:
            u = clamp((frame-start)/(end-start))
            t0, p0 = keys[max(0, i-1)]
            t3, p3 = keys[min(len(keys)-1, i+2)]
            d0 = (b-p0) * ((end-start)/(end-t0)) if i else a*0
            d1 = (p3-a) * ((end-start)/(t3-start)) if i < len(keys)-2 else b*0
            return a.lerp(b, smooth(u)) + u*(1-u)*((1-u)*d0-u*d1)
    return keys[-1][1].copy()


def turn_keys(keys, frame):
    for (a, q), (b, r) in zip(keys, keys[1:]):
        if frame <= b:
            return q.slerp(r, smooth((frame-a)/(b-a)))
    return keys[-1][1]


def update():
    bpy.context.view_layer.update()


def set_rotation(rig, name, rotation):
    bone = rig.pose.bones[name]
    pose = rotation.to_matrix().to_4x4()
    pose.translation = bone.head
    bone.matrix = pose
    update()


def solve_from_ready(rig, upper, lower, target, pole, ready):
    # Transport the reference roll along each new limb direction.
    a, b = rig.pose.bones[upper], rig.pose.bones[lower]
    start = a.head.copy()
    axis = Vector(target) - start
    direction = axis.normalized()
    l1, l2 = a.length, b.length
    length = max(abs(l1-l2)+.00002, min(l1+l2-.00002, axis.length))
    along = (l1*l1-l2*l2+length*length)/(2*length)
    bend = (pole - direction*pole.dot(direction)).normalized()
    elbow = start + direction*along + bend*math.sqrt(max(0, l1*l1-along*along))
    for bone, vector in ((a, elbow-start), (b, start+direction*length-elbow)):
        ref = ready[bone.name].to_quaternion()
        set_rotation(rig, bone.name, (ref @ Vector((0,1,0))).rotation_difference(vector.normalized()) @ ref)


def reference_pole(ready, upper, lower, endpoint):
    line = (ready[endpoint].translation - ready[upper].translation).normalized()
    delta = ready[lower].translation-ready[upper].translation
    return (delta-line*delta.dot(line)).normalized()


def make_action(rig, name, end, cyclic, callback):
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    action.use_cyclic = cyclic
    assign(rig, action)
    previous = {}
    scene = bpy.context.scene
    for frame in range(1, end+1):
        scene.frame_set(frame)
        callback(frame)
        for bone in rig.pose.bones:
            rotation = bone.rotation_quaternion
            if bone.name in previous and rotation.dot(previous[bone.name]) < 0:
                rotation.negate()
            previous[bone.name] = rotation.copy()
            for channel in ("location", "rotation_quaternion", "scale"):
                bone.keyframe_insert(data_path=channel, frame=frame, group=bone.name)
    for layer in action.layers:
        for strip in layer.strips:
            for bag in strip.channelbags:
                for curve in bag.fcurves:
                    for key in curve.keyframe_points:
                        key.interpolation = "LINEAR"
    return action


def export(rig, action, end):
    scene = bpy.context.scene
    assign(rig, action)
    scene.name = action.name
    scene.frame_start, scene.frame_end = 1, end
    scene.frame_set(1)
    bpy.ops.object.select_all(action="DESELECT")
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    path = OUT / "export" / f"Member_A@{action.name}.fbx"
    bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, object_types={"ARMATURE"},
                            apply_scale_options="FBX_SCALE_ALL", bake_space_transform=False,
                            axis_forward="-Z", axis_up="Y", add_leaf_bones=False,
                            use_armature_deform_only=True, armature_nodetype="NULL",
                            bake_anim=True, bake_anim_use_all_actions=False,
                            bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
                            bake_anim_simplify_factor=0, bake_anim_step=1)
    return path


def angle(a, b):
    q = a.rotation_difference(b)
    return math.degrees(2*math.atan2(Vector((q.x, q.y, q.z)).length, abs(q.w)))


def snapshot(rig):
    return {b.name: b.matrix.copy() for b in rig.pose.bones}


def difference(a, b):
    return {
        "rotation_deg": max(angle(a[n].to_quaternion(), b[n].to_quaternion()) for n in a),
        "position_m": max((a[n].translation-b[n].translation).length for n in a),
    }


def unity(point):
    return [-point.x, point.z, -point.y]


def rally_pose(rig, name, frame, ready, local_ready, grip):
    for bone in rig.pose.bones:
        bone.matrix_basis = local_ready[bone.name]
    update()
    end = END[name]
    if frame in (1, end):
        return
    initial = ready["hand_r"] @ grip
    t = (frame-1)/(end-1)
    left = ready["hand_l"].translation.copy()
    wrist = ready["hand_r"].translation.copy()
    orientation = initial.to_quaternion()
    if name == IDLE:
        transfer = math.sin(math.tau*t) * math.sin(math.pi*t)
        rise = math.sin(math.tau*t)**2
        shift = Vector((.035*transfer, -.010*rise, .024*rise))
        yaw, lean = 5*transfer, 3*rise
        wrist += Vector((.016*transfer, -.011*rise, .021*rise))
        left += Vector((.018*transfer, -.009*rise, .017*rise))
        orientation = Quaternion((0, 1, 0), .13*transfer) @ orientation
    else:
        keys = STROKES[name]
        wrist = spline([(1, wrist), *[(k[0], Vector(k[1])) for k in keys], (end, wrist)], frame)
        orientation = turn_keys([(1, orientation), *[(k[0], axes(k[2], k[3]).to_quaternion()) for k in keys],
                                 (end, orientation)], frame)
        motion = spline([(1, Vector((0, 0, 0, 0))), *[(k[0], Vector(k[4:])) for k in keys],
                         (end, Vector((0, 0, 0, 0)))], frame)
        shift = Vector((motion.x, -.0015*max(0, motion.w), motion.y))
        yaw, lean = motion.z, motion.w
        if name == SERVE:
            left = spline([(1, left), *[(f, Vector(v)) for f, v in SERVE_LEFT], (end, left)], frame)
        elif name == BACKHAND:
            left = spline([(1, left), (12, Vector((.239,-.296,1.035))), (20, Vector((.250,-.274,1.050))),
                           (27, Vector((.196,-.230,1.067))), (34, Vector((.155,-.307,1.089))), (end, left)], frame)
        else:
            left = spline([(1, left), (12, Vector((.141,-.322,1.348))), (18, Vector((.143,-.338,1.375))),
                           (23, Vector((.245,-.271,1.175))), (30, Vector((.299,-.222,1.039))), (end, left)], frame)

    for bone_name, amount in zip(SPINE, (.42, .53, .69, .93, .93, .93, .47, .24)):
        delta = Quaternion((0,0,1), math.radians(yaw*amount)) @ Quaternion((1,0,0), math.radians(lean*amount))
        bone = rig.pose.bones[bone_name]
        if bone_name == "pelvis":
            pose = (delta @ ready[bone_name].to_quaternion()).to_matrix().to_4x4()
            pose.translation = ready[bone_name].translation + shift
            bone.matrix = pose
            update()
        else:
            set_rotation(rig, bone_name, delta @ ready[bone_name].to_quaternion())
    excess = 0.
    for side in ("r", "l"):
        thigh, calf = (rig.pose.bones[n+"_"+side] for n in ("thigh","calf"))
        leg = thigh.head-ready["foot_"+side].translation
        reach = thigh.length+calf.length-.001
        vertical = math.sqrt(max(0,reach*reach-leg.x*leg.x-leg.y*leg.y))
        excess = max(excess,leg.z-vertical)
    if excess:
        pelvis = rig.pose.bones["pelvis"]
        pose = pelvis.matrix.copy()
        pose.translation.z -= excess
        pelvis.matrix = pose
        update()
    for side in ("r", "l"):
        upper, lower, foot, toe = (n+"_"+side for n in ("thigh", "calf", "foot", "ball"))
        solve_from_ready(rig, upper, lower, ready[foot].translation, reference_pole(ready, upper, lower, foot), ready)
        rig.pose.bones[foot].matrix = ready[foot]
        update()
        rig.pose.bones[toe].matrix = ready[toe]
        update()

    for side, target in (("l", left), ("r", wrist)):
        upper, lower, hand = (n+"_"+side for n in ("upperarm", "lowerarm", "hand"))
        ref_pole = reference_pole(ready, upper, lower, hand)
        strength = smooth((frame-1)/8)*smooth((end-frame)/8)
        route = (.82,.22,-.58) if side == "l" else (-.81,.20,-.57)
        if name == SMASH and side == "r":
            raised = smooth((frame-5)/8)*smooth((28-frame)/9)
            route = Vector(route).lerp(Vector((-.96,.08,.23)),raised)
        pole = ref_pole.lerp(Vector(route), strength if name != IDLE else strength*.12)
        solve_from_ready(rig, upper, lower, target, pole, ready)
        if side == "r":
            set_rotation(rig, hand, (orientation @ grip.to_quaternion().inverted()))
        elif name == SERVE:
            fingers, _, palm, *_ = hand_anatomy(rig, "l")
            hold = smooth((frame-1)/8)*smooth((31-frame)/10)
            opened = (axes((-.29,-.96,.07), (0,0,1)) @ axes(fingers, palm).inverted()).to_quaternion()
            set_rotation(rig, hand, ready[hand].to_quaternion().slerp(opened, hold))
            for digit in DIGITS:
                for i in range(1, 4):
                    bone = rig.pose.bones[f"{digit}_0{i}_l"]
                    bone.rotation_quaternion = bone.rotation_quaternion.slerp(Quaternion(), hold)
        else:
            tilt = Quaternion((1,0,0), (left.z-ready[hand].translation.z)*.9)
            set_rotation(rig, hand, tilt @ ready[hand].to_quaternion())
    update()


def foot_diameter(samples):
    return max((p-q).length for p in samples for q in samples)


def qa_body(mesh):
    sys.path.insert(0, str(QA))
    import qa_check
    return qa_check.run(objects=[mesh.name], profile="game", no_modifiers=True)


def checks(rig, mesh, action, end, ready, bat, grip):
    scene = bpy.context.scene
    assign(rig, action)
    feet = {n: [] for n in ("Root", "foot_l", "foot_r", "ball_l", "ball_r")}
    slab = ((-.7625, -EDGE-2.74, .714), (.7625, -EDGE, .76))
    hand_groups = {g.index for g in mesh.vertex_groups if g.name.startswith(("hand_", *DIGITS))}
    mask = np.array([sum(g.weight for g in v.groups if g.group in hand_groups) > .5 for v in mesh.data.vertices])
    clearance = {"bat_min_over_table_m": None, "hand_min_over_table_m": None,
                 "bat_intersecting_triangles": 0, "body_intersecting_triangles": 0}
    palm, forward, bat_at = {}, {}, {}
    samples = [1+k*.5 for k in range(2*(end-1)+1)]
    for f in samples:
        scene.frame_set(int(f), subframe=f%1)
        for n, positions in feet.items():
            positions.append(rig.pose.bones[n].head.copy())
        matrix = held_bat(rig, grip)
        bat_at[f] = matrix @ BAT_CENTRE
        bat.matrix_world = matrix
        update()
        ev = mesh.evaluated_get(bpy.context.evaluated_depsgraph_get())
        evaluated = ev.to_mesh()
        verts = np.empty(len(evaluated.vertices)*3, dtype=np.float32)
        evaluated.vertices.foreach_get("co", verts)
        verts = verts.reshape(-1,3)
        clearance["body_intersecting_triangles"] += box_intersections(evaluated, *slab)
        hand_inside = mask & (abs(verts[:,0]) <= .7625) & (verts[:,1] <= -EDGE)
        if hand_inside.any():
            value = float(verts[hand_inside, 2].min()) - .76
            prev = clearance["hand_min_over_table_m"]
            clearance["hand_min_over_table_m"] = value if prev is None else min(prev, value)
        ev.to_mesh_clear()
        points = [matrix @ v.co for v in bat.data.vertices]
        over = [p.z for p in points if abs(p.x) <= .7625 and p.y <= -EDGE]
        if over:
            value = min(over)-.76
            prev = clearance["bat_min_over_table_m"]
            clearance["bat_min_over_table_m"] = value if prev is None else min(prev, value)
        if min(p.y for p in points) <= -EDGE and min(p.z for p in points) < .76 < max(p.z for p in points)+.046:
            transformed = bat.data.copy()
            transformed.transform(matrix)
            clearance["bat_intersecting_triangles"] += box_intersections(transformed, *slab)
            bpy.data.meshes.remove(transformed)
        if f == 1:
            first = snapshot(rig)
        if f == end:
            last = snapshot(rig)
        if f == int(f):
            forward[f] = -rig.pose.bones["hand_r"].head.y
        if action.name == SERVE:
            palm[f] = palm_point(rig)
    rec = dict(frames=[1,end], fps=FPS, duration_s=(end-1)/FPS,
               frame_samples=len(samples), root_drift_m=foot_diameter(feet.pop("Root")),
               planted_drift_m={n:foot_diameter(p) for n,p in feet.items()}, table=clearance,
               seam=difference(first,last), first_vs_ready=difference(ready,first), last_vs_ready=difference(ready,last))
    f = CONTACT.get(action.name)
    if f:
        scene.frame_set(f)
        root = rig.pose.bones["Root"].head
        rec["contact"] = dict(frame=f, time_s=(f-1)/FPS, bat_centre_unity_m=unity(bat_at[f]-root),
                              head_joint_height_m=rig.pose.bones["head"].head.z)
    if action.name == FOREHAND:
        rec["peak_wrist_reach_frame"] = max(forward, key=forward.get)
        rec["peak_bat_centre_reach_frame"] = max(bat_at, key=lambda fr: -bat_at[fr].y)
        rec["root_unity_m"] = unity(ready["Root"].translation)
        rec["forward_unity"] = [0,0,1]
        rec["root_rotation_quaternion_blender_wxyz"] = list(ready["Root"].to_quaternion())
    if action.name == SERVE:
        origin = palm[RELEASE]+Vector((0,0,.020))
        flight = (CONTACT[SERVE]-RELEASE)/FPS
        displacement = bat_at[CONTACT[SERVE]]-origin
        velocity = displacement/flight+Vector((0,0,9.81*flight*.5))
        apex_time = velocity.z/9.81
        height = velocity.z*apex_time*.5
        rec["toss"] = dict(release_frame=RELEASE, release_time_s=(RELEASE-1)/FPS,
                           left_palm_unity_m=unity(palm[RELEASE]), ball_radius_m=.020,
                           planned_rise_m=height, launch_velocity_unity_m_s=unity(velocity),
                           toss_angle_from_vertical_deg=math.degrees(math.atan2(Vector((velocity.x,velocity.y)).length,velocity.z)),
                           planned_ball_apex_unity_m=unity(origin+velocity*apex_time-Vector((0,0,height))),
                           apex_time_s=(RELEASE-1)/FPS+apex_time, next_frame_palm_rise_m=palm[RELEASE+1].z-palm[RELEASE].z)
    return rec


def fbx_header_fps(path):
    # Read the declared time mode from the FBX, independently of Blender's import scene FPS.
    from io_scene_fbx import parse_fbx
    data, _version = parse_fbx.parse(str(path))
    global_settings = next(elem for elem in data.elems if elem.id == b"GlobalSettings")
    properties = next(elem for elem in global_settings.elems if elem.id == b"Properties70")
    settings = {elem.props[0]: elem.props[-1] for elem in properties.elems}
    mode = settings[b"TimeMode"]
    return {0: 30, 6: 30, 9: 29.97, 10: 25, 11: 24, 13: 23.976, 14: settings.get(b"CustomFrameRate")}.get(mode)


def verify_exports(paths, report):
    baseline, reference_first = None, None
    for name, path in paths.items():
        bpy.ops.wm.read_homefile(use_empty=True)
        scene = bpy.context.scene
        scene.render.fps = FPS
        bpy.ops.import_scene.fbx(filepath=str(path), use_anim=True)
        armatures = [ob for ob in scene.objects if ob.type == "ARMATURE"]
        assert len(armatures) == 1
        rig = armatures[0]
        bones = {b.name: b.parent.name if b.parent else None for b in rig.data.bones}
        if baseline is None:
            baseline = bones
        acts = list(bpy.data.actions)
        assert len(acts) == 1 and (name == FOREHAND or acts[0].name.endswith(name)), [a.name for a in acts]
        assert name == FOREHAND or not any(ob.type == "MESH" for ob in scene.objects)
        assign(rig, acts[0])
        first_frame, last_frame = map(round, acts[0].frame_range)
        assert name == FOREHAND or last_frame-first_frame == END[name]-1, (name, first_frame, last_frame)
        scene.frame_set(first_frame)
        first = snapshot(rig)
        if reference_first is None:
            reference_first = first
        feet = {k: [] for k in ("Root","foot_l","foot_r","ball_l","ball_r")}
        for frame in range(first_frame, last_frame+1):
            scene.frame_set(frame)
            for key, positions in feet.items():
                positions.append(rig.matrix_world @ rig.pose.bones[key].head)
        drift = {k:foot_diameter(v) for k,v in feet.items()}
        seam = difference(first, snapshot(rig))
        rec = dict(fps=fbx_header_fps(path), action=acts[0].name, action_count=len(acts),
                   frames=[first_frame,last_frame], bones=len(bones), hierarchy_matches_rally=bones==baseline,
                   bytes=path.stat().st_size, drift_m=drift, seam=seam)
        if name != FOREHAND:
            rec["ready_difference"] = [difference(reference_first, first), difference(reference_first, snapshot(rig))]
            assert rec["fps"] == FPS and len(bones) == 53 and bones == baseline, rec
            assert drift["Root"] < 1e-5 and max(drift.values()) < .01 and seam["rotation_deg"] < 1, rec
            assert max(v["rotation_deg"] for v in rec["ready_difference"]) < 1, rec
        report[name]["fbx"] = rec


def build():
    REVIEW.mkdir(parents=True, exist_ok=True)
    inputs = (SOURCE, BAT, REFERENCE)
    hashes = {str(p.relative_to(ART.parent)): hashlib.sha256(p.read_bytes()).hexdigest() for p in inputs}
    rig, mesh, ref = load()
    scene = bpy.context.scene
    body_qa = qa_body(mesh)
    ready = snapshot(rig)
    local_ready = {b.name:b.matrix_basis.copy() for b in rig.pose.bones}
    bat = bat_mesh()
    grip = bat_grip(rig)
    report = {FOREHAND:checks(rig, mesh, ref, 41, ready, bat, grip)}
    for b in rig.pose.bones:
        b.rotation_mode = "QUATERNION"
    paths = {FOREHAND:REFERENCE}
    for name, end in END.items():
        action = make_action(rig, name, end, name != SERVE,
                             lambda f: rally_pose(rig, name, f, ready, local_ready, grip))
        report[name] = checks(rig, mesh, action, end, ready, bat, grip)
        paths[name] = export(rig, action, end)
    # Keep the new source blend focused on the four authored clips.
    bpy.data.actions.remove(ref)
    bpy.data.objects.remove(bat, do_unlink=True)
    assign(rig, bpy.data.actions[BACKHAND])
    scene.name = "Rally Animations"
    scene.frame_end = END[BACKHAND]
    scene.frame_set(1)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(BLEND))
    verify_exports(paths, report)
    assert all(hashlib.sha256(p.read_bytes()).hexdigest() == hashes[str(p.relative_to(ART.parent))] for p in inputs)
    (REVIEW/"checks.json").write_text(json.dumps(dict(clips=report, member_game_qa=body_qa, input_sha256=hashes,
                                                    table_end_from_root_m=EDGE, table_size_m=[1.525,2.74,.76],
                                                    table_top_thickness_m=.046,
                                                    forehand_contact_basis="CharacterKit.contactTime=0.53; nearest 25 fps sample",
                                                    blend_bytes=BLEND.stat().st_size), indent=2)+"\n")
    for name in END:
        entry = report[name]
        assert max(entry["planted_drift_m"].values()) < .01 and entry["root_drift_m"] < 1e-5, entry
        assert max(entry[k]["rotation_deg"] for k in ("seam","first_vs_ready","last_vs_ready")) < 1, entry
        assert entry["table"]["body_intersecting_triangles"] == entry["table"]["bat_intersecting_triangles"] == 0, entry
        assert all(value is None or value > 0 for key, value in entry["table"].items() if "min_over" in key), entry
    toss = report[SERVE]["toss"]
    assert toss["planned_rise_m"] >= .16 and toss["toss_angle_from_vertical_deg"] < 10, toss
    assert toss["left_palm_unity_m"][2] < EDGE, toss
    assert abs(CONTACT[BACKHAND]-CONTACT[FOREHAND]) <= 1 and abs(CONTACT[SMASH]-CONTACT[FOREHAND]) <= 1


def box(name, centre, size, colour):
    bpy.ops.mesh.primitive_cube_add(size=1, location=centre)
    obj = bpy.context.object
    obj.name, obj.dimensions = name, size
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*colour,1)
    obj.data.materials.append(mat)
    return obj


def review_camera(width=220, height=245):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.render.resolution_x, scene.render.resolution_y = width, height
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "TEXTURE"
    scene.display.shading.show_shadows = True
    scene.display.shading.show_cavity = True
    scene.display.shading.cavity_type = "BOTH"
    scene.display.render_aa = "FXAA"
    scene.world = scene.world or bpy.data.worlds.new("Review world")
    scene.world.color = (.19,.22,.24)
    scene.display.shading.background_type = "WORLD"
    data = bpy.data.cameras.new("Review Camera")
    camera = bpy.data.objects.new("Review Camera", data)
    scene.collection.objects.link(camera)
    scene.camera = camera
    data.type = "ORTHO"
    return camera


def camera_view(camera, position, target, scale):
    camera.location = position
    camera.rotation_euler = (Vector(target)-camera.location).to_track_quat("-Z","Y").to_euler()
    camera.data.ortho_scale = scale


def sheet(folder, name, frames, views, callback, notes=None):
    """Render into temporary storage and use Pillow for frame labels."""
    scene = bpy.context.scene
    with tempfile.TemporaryDirectory(prefix="trainoro-sheet-") as directory:
        for row, view in enumerate(views):
            for col, frame in enumerate(frames):
                scene.frame_set(frame)
                callback(view, frame)
                scene.render.filepath = str(Path(directory)/f"{row}_{col}.png")
                bpy.ops.render.render(write_still=True)
        metadata = dict(name=name, frames=frames, views=views, notes=notes or {})
        subprocess.run(["python3", "-c", """
from PIL import Image, ImageDraw, ImageFont
from pathlib import Path
import json, sys
input_dir, out, meta = Path(sys.argv[1]), Path(sys.argv[2]), json.loads(sys.argv[3])
width, height = Image.open(input_dir/'0_0.png').size
canvas = Image.new('RGB',(width*len(meta['frames']),32+(height+24)*len(meta['views'])),(24,30,37))
draw = ImageDraw.Draw(canvas)
font = ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf',14)
draw.text((10,7),meta['name']+'   |   25 fps',font=font,fill='#f7f7f1')
for row,view in enumerate(meta['views']):
    for col,frame in enumerate(meta['frames']):
        x,y = col*width,32+row*(height+24)
        canvas.paste(Image.open(input_dir/f'{row}_{col}.png').convert('RGB'),(x,y))
        note = meta['notes'].get(str(frame),'')
        draw.text((x+5,y+height+3),f'{view}  {frame:02d}  {(frame-1)/25:.2f}s  {note}',font=font,fill='#f7f7f1')
canvas.save(out)
""", directory, str(folder/f"{name}_contact_sheet.png"), json.dumps(metadata)], check=True)


def grip_preview(rig, pivot):
    # Runtime Grip.Make curls the three lower fingers and lays the index and thumb on the rubbers.
    _, across, _, *_ = hand_anatomy(rig, "r")
    hand = rig.pose.bones["hand_r"]
    axis = hand.matrix.to_3x3() @ -across
    for digit, first in (("middle",70),("ring",72),("pinky",75)):
        for i, deg in enumerate((first,85,50), 1):
            name = f"{digit}_0{i}_r"
            rotation = rig.pose.bones[name].matrix.to_quaternion()
            set_rotation(rig,name,Quaternion(axis,math.radians(deg)) @ rotation)
    normal = -(pivot.to_3x3() @ Vector((0,1,0)))
    for digit, distance in (("index",-.013),("thumb",.013)):
        for i in range(1,4):
            bone = rig.pose.bones[f"{digit}_0{i}_r"]
            endpoint = (rig.pose.bones[f"{digit}_0{i+1}_r"].head if i < 3
                        else bone.head + (bone.head-bone.parent.head)*.8)
            offset = endpoint-bone.head
            if offset.length < .0001:
                continue
            tangent = offset-normal*offset.dot(normal)
            desired = max(-offset.length,min(offset.length,distance-normal.dot(bone.head-pivot.translation)))
            dst = tangent.normalized()*math.sqrt(max(0,offset.length_squared-desired*desired))+normal*desired
            set_rotation(rig,bone.name,offset.rotation_difference(dst) @ bone.matrix.to_quaternion())


def render():
    bpy.ops.wm.open_mainfile(filepath=str(BLEND))
    rig = bpy.data.objects["Member_A"]
    bat = bat_mesh()
    grip = bat_grip(rig)
    camera = review_camera()
    scene = bpy.context.scene
    bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=8, radius=.020)
    ball = bpy.context.object
    ball.name = "Review only - serve ball"
    mat = bpy.data.materials.new("Ball")
    mat.diffuse_color = (.94,.70,.18,1)
    ball.data.materials.append(mat)
    data = json.loads((REVIEW/"checks.json").read_text())["clips"][SERVE]["toss"]
    vx, vz, vy = data["launch_velocity_unity_m_s"]
    velocity = Vector((-vx,-vy,vz))
    box("Floor", (0,-.8,-.028), (5,6,.05), (.22,.265,.275))
    box("Table top", (0,-EDGE-1.37,.737), (1.525,2.74,.046), (.035,.19,.31))
    for x in (-.738,.738):
        box("Sideline", (x,-EDGE-1.37,.761), (.017,2.74,.002), (.86,.88,.82))
    box("End line", (0,-EDGE-.008,.761), (1.5,.017,.002), (.86,.88,.82))
    box("Net", (0,-EDGE-1.37,.835), (1.575,.007,.1525), (.08,.11,.15))
    box("Net tape", (0,-EDGE-1.37,.9125), (1.575,.013,.012), (.86,.88,.82))
    for x in (-.57,.57):
        box("Table leg", (x,-EDGE-.30,.352), (.052,.060,.704), (.11,.13,.17))
    frames = {BACKHAND:[1,8,15,19,22,26,34,41], SMASH:[1,9,16,20,22,26,31,41],
              SERVE:[1,14,24,28,32,35,42,56], IDLE:[1,10,19,27,37,44,52,61]}
    views = {"front":((.72,-4.5,2.12),(0,-.19,.84),2.02),
             "side":((-4.3,-.08,1.55),(0,-.24,.84),2.03)}
    for name in END:
        assign(rig,bpy.data.actions[name])
        origin = None
        if name == SERVE:
            scene.frame_set(RELEASE)
            origin = palm_point(rig)+Vector((0,0,.020))
        def stage(view, frame):
            # Re-evaluate the action before posing the preview grip.
            bpy.context.scene.frame_set(frame)
            bat.matrix_world = held_bat(rig,grip)
            grip_preview(rig,bat.matrix_world.copy())
            ball.hide_render = name != SERVE or not 8 <= frame <= CONTACT[SERVE]
            if not ball.hide_render:
                elapsed = (frame-RELEASE)/FPS
                ball.location = (palm_point(rig)+Vector((0,0,.020)) if elapsed <= 0 else
                                 origin+velocity*elapsed-Vector((0,0,9.81*elapsed*elapsed*.5)))
            camera_view(camera,*views[view])
        notes = {}
        if name in CONTACT:
            notes[CONTACT[name]] = "contact"
        if name == SERVE:
            notes[RELEASE] = "release"
        sheet(REVIEW,name,frames[name],list(views),stage,notes)


if __name__ == "__main__":
    run_and_exit(render if "--render" in sys.argv else build)
