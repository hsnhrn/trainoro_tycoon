"""Build ANIM-005 without rewriting the ANIM-004 assets.

Run with Blender -b -noaudio -t 2 --python-exit-code 1 -P <this script>.
Pass -- --render to render the existing blend, or -- --check to check it
and reimport the FBXs. Add clip names after --render to review a subset.
"""
import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
# ANIM-004's helpers import ANIM-001, which parses its own CLI at import time.
# Save this script's arguments and shield them from that parser.
ARGS = []
if "--" in sys.argv:
    separator = sys.argv.index("--")
    ARGS = sys.argv[separator + 1:]
    del sys.argv[separator:]
import build_technique_anims as T
from build_technique_anims import R, assign, box_intersections, run_and_exit

OUT = T.OUT
REVIEW = OUT / "review/ANIM-005"
BLEND = OUT / "TechniqueAnims005.blend"
EXPORT = OUT / "export"
FPS, EDGE = T.FPS, T.EDGE
HIT = 22
SERVE_HIT, RELEASE = 51, 34
STROKES = {
    # App ID, retreat in metres, forward step in metres.
    "TT_Rally_FhTopspin": ("fhTopspin", .25, 0),
    "TT_Rally_BhTopspin": ("bhTopspin", .15, 0),
    "TT_Rally_FhPush": ("fhPush", 0, .04),
    "TT_Rally_BhPush": ("bhPush", 0, .04),
    "TT_Rally_FhBlock": ("fhBlock", 0, .11),
    "TT_Rally_BhBlock": ("bhBlock", 0, .095),
    "TT_Rally_FhFlick": ("fhFlick", 0, .04),
    "TT_Rally_BhFlick": ("bhFlick", 0, .04),
    "TT_Rally_FhCounter": ("fhCounter", .15, 0),
    "TT_Rally_BhCounter": ("bhCounter", .10, 0),
    "TT_Rally_FhChop": ("fhChop", .80, 0),
    "TT_Rally_BhChop": ("bhChop", .80, 0),
    "TT_Rally_FhLob": ("fhLob", 1.20, 0),
}
SERVES = {
    # App ID, app bat target X and Z in Blender's left/forward convention.
    "TT_Serve_ReversePendulum": ("srv_fh_reverse_pendulum", .10, .16),
    "TT_Serve_Tomahawk": ("srv_fh_tomahawk", .10, .16),
    "TT_Serve_BhBackspin": ("srv_bh_backspin", .30, .16),
    "TT_Serve_FastLong": ("srv_fh_fast_long", .10, .115),
    "TT_Serve_HighToss": ("srv_fh_high_toss", .10, .16),
    "TT_Serve_SideTopspin": ("srv_fh_pendulum_side_topspin", .10, .16),
}
NAMES = (*STROKES, *SERVES)
FEET = ("ankles", "toes")
SLAB = ((-.7625, -EDGE - 2.74, .714), (.7625, -EDGE, .76))


def stroke(name, t):
    app, retreat, advance = STROKES[name]
    distance = retreat - advance
    outbound, inbound = (.04, .76), (1.00, 1.56)
    s = R.smooth((t - outbound[0]) / (outbound[1] - outbound[0]))
    r = R.smooth((t - inbound[0]) / (inbound[1] - inbound[0]))
    pose = T.sample(app, t, Vector((0, -T.BACK + distance * (s - r), 0)))
    stance = T.sample(app, .84, Vector((0, -T.BACK + distance, 0)))
    # Use the app's impact stance. Move each foot on its own arc and lock its
    # footprint between steps, with a second shuffle for the defensive strokes.
    mid = T.mix(T.READY, stance, .5)
    first = T.RIGHT if app.startswith("fh") or retreat >= .8 else T.LEFT
    a, b = (outbound if t <= 1 else inbound)
    start, end = (T.READY, stance) if t <= 1 else (stance, T.READY)
    if retreat >= .8:
        split = (a + b) * .5
        if t < split:
            end, b = mid, split
        else:
            start, a = mid, split
    feet = T.stepped(start, end, t, a, b, first if t <= 1 else 1 - first)
    for key in FEET:
        pose[key] = feet[key]
    return pose


def serve(name, t):
    app, x, z = SERVES[name]
    impact = T.frame_of(T.DATA[app]["frames"][SERVE_HIT - 1 - round(T.SERVE_LEAD * FPS)])
    offset = Vector((x - impact["bat"].x, -z - impact["bat"].y, 0))
    stance = T.sample(app, 0, offset)

    def serve_pose(s):
        pose = T.sample(app, s, offset)
        # Keep each footprint fixed while allowing the app's heel lifts and pivots.
        for foot in (T.LEFT, T.RIGHT):
            ank = pose["ankles"][foot]
            shift = stance["ankles"][foot] - ank
            shift.z = 0
            for key in FEET:
                pose[key][foot] += shift
        return pose

    if t <= T.SERVE_LEAD:
        return T.stepped(T.READY, stance, t, .04, T.SERVE_LEAD, T.LEFT)
    recovery = 2.24
    if t <= recovery:
        return serve_pose(t - T.SERVE_LEAD)
    out = T.stepped(serve_pose(recovery - T.SERVE_LEAD), T.READY, t, recovery, 2.68, T.RIGHT)
    back = Vector((0, .15 * math.sin(math.pi * R.smooth((t - recovery) / (T.SERVE_END - recovery))), 0))
    for key in out.keys() - set(T.DIRECTIONS + FEET):
        value = out[key]
        out[key] = [p + back for p in value] if isinstance(value, list) else value + back
    return out


def toss_height(name, elapsed):
    # Preview the high toss the game will draw while preserving both event frames.
    return (15.5 if name == "TT_Serve_HighToss" else 9.81) * .5 * elapsed * (T.SERVE_HIT - T.SERVE_RELEASE - elapsed)


def envelope(t, rise, plateau, fall, finish):
    return R.smooth((t - rise) / (plateau - rise)) * R.smooth((finish - t) / (finish - fall))


def hand_offsets(name, t):
    left = Vector((0, 0, 0))
    right = left.copy()
    if name in SERVES:
        left.y = .12 * envelope(t, 2.34, 2.49, 2.58, 2.76)
    if name == "TT_Rally_BhTopspin":
        left = Vector((0, .13, .085)) * envelope(t, .21, .37, .75, .99)
    if name in ("TT_Rally_FhPush", "TT_Rally_FhFlick"):
        left = Vector((0, .17, .086)) * envelope(t, .31, .48, 1.08, 1.49)
    if name.endswith(("Push", "Flick", "Block")):
        lift = .09 if name.endswith(("Push", "Flick")) else .05
        right.z = lift * envelope(t, .48, .74, 1.30, 1.53)
    return left, right


class Rig(T.Rig):
    """Keep ANIM-004's retarget, with local hand clearance for the fixed-height table."""

    def apply_with_clearance(self, w, look, hold, offsets):
        self.offsets = offsets
        self.apply(w, look, hold)

    def arm(self, w, side, i, sign, hold):
        super().arm(w, side, i, sign, hold)
        offset = self.offsets[i]
        if offset.length_squared < 1e-12:
            return
        bones = self.rig.pose.bones
        upper, lower, hand = (bones[f"{part}_{side}"] for part in ("upperarm", "lowerarm", "hand"))
        start, elbow, wrist = (b.head.copy() for b in (upper, lower, hand))
        target = wrist + offset
        axis = (target - start).normalized()
        a, b = (elbow - start).length, (wrist - elbow).length
        reach = min((target - start).length, a + b - .001)
        along = (a * a - b * b + reach * reach) / (2 * reach)
        pole = elbow - start
        pole = (pole - axis * pole.dot(axis)).normalized()
        elbow_target = start + axis * along + pole * math.sqrt(max(0, a * a - along * along))
        wrist_target = start + axis * reach
        rotations = [p.matrix.to_quaternion() for p in (upper, lower, hand)]
        for bone, original, corrected, rotation in (
            (upper, elbow - start, elbow_target - start, rotations[0]),
            (lower, wrist - elbow, wrist_target - elbow_target, rotations[1]),
        ):
            R.set_rotation(self.rig, bone.name, original.rotation_difference(corrected) @ rotation)
        R.set_rotation(self.rig, hand.name, rotations[2])


def pose(body, name, frame):
    t = (frame - 1) / FPS
    far = Vector((0, -EDGE - 1.6, 1.0))
    if name in SERVES:
        w = serve(name, t)
        hold = R.smooth(t / .4) * R.smooth((T.SERVE_HIT - t) / .3)
        if t <= T.SERVE_HIT:
            ball = w["ballPalm"].copy()
            if t > T.SERVE_RELEASE:
                ball.z = 1.05 + toss_height(name, t - T.SERVE_RELEASE)
            look = far.lerp(ball, R.smooth((t - .3) / .4))
        else:
            look = w["bat"].lerp(far, R.smooth((t - T.SERVE_HIT) / .25))
    else:
        w = stroke(name, t)
        hold = 0
        lead = R.smooth((t - .49) / .3)
        follow = R.smooth((1.14 - t) / .25)
        look = far.lerp(w["bat"], .7 * lead * follow)
    body.apply_with_clearance(w, look, hold, hand_offsets(name, t))


def build():
    REVIEW.mkdir(parents=True, exist_ok=True)
    rig, _, reference = R.load()
    body = Rig(rig, R.bat_grip(rig))
    for bone in rig.pose.bones:
        bone.rotation_mode = "QUATERNION"
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    for name in NAMES:
        end = 70 if name in SERVES else 41
        action = R.make_action(rig, name, end, name in STROKES, lambda f: pose(body, name, f))
        R.export(rig, action, end)
    bpy.data.actions.remove(reference)
    assign(rig, bpy.data.actions[NAMES[0]])
    scene.name = "ANIM-005 Technique"
    scene.frame_start, scene.frame_end = 1, 41
    scene.frame_set(1)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(BLEND))
    check()


def body_overlap(mesh, rec):
    evaluated = mesh.evaluated_get(bpy.context.evaluated_depsgraph_get())
    data = evaluated.to_mesh()
    count = box_intersections(data, *SLAB)
    rec["lowest_toe_m"] = min(rec["lowest_toe_m"], min(v.co.z for v in data.vertices))
    evaluated.to_mesh_clear()
    return count


def overlap(rig, mesh, bat, matrix, rec, frame):
    authored = body_overlap(mesh, rec)
    R.grip_preview(rig, matrix)
    runtime = body_overlap(mesh, rec)
    data = bat.data.copy()
    data.transform(matrix)
    bat_count = box_intersections(data, *SLAB)
    bpy.data.meshes.remove(data)
    for kind, count in (("body", max(authored, runtime)), ("bat", bat_count)):
        rec[f"{kind}_in_table"] += count
        if count:
            rec.setdefault(f"{kind}_frames", []).append(frame)


def check():
    bpy.ops.wm.open_mainfile(filepath=str(T.BLEND))
    rig = bpy.data.objects["Member_A"]
    assign(rig, bpy.data.actions["TT_Rally_Drive"])
    bpy.context.scene.frame_set(1)
    ready = R.snapshot(rig)

    bpy.ops.wm.open_mainfile(filepath=str(BLEND))
    rig, mesh = (bpy.data.objects[key] for key in ("Member_A", "Member_A_Mesh"))
    bat, grip = R.bat_mesh(), R.bat_grip(rig)
    scene = bpy.context.scene
    report = {}
    for name in NAMES:
        is_serve = name in SERVES
        app = SERVES[name][0] if is_serve else STROKES[name][0]
        action = bpy.data.actions[name]
        assign(rig, action)
        end = 70 if is_serve else 41
        hit = SERVE_HIT if is_serve else HIT
        rec = dict(frames=end, body_in_table=0, bat_in_table=0, lowest_toe_m=1., direction_error_deg=0.,
                   contact_frame=hit, contact_s=(hit - 1) / FPS, app_id=app, frame_samples=2 * end - 1)
        lead = T.SERVE_LEAD if is_serve else 0
        assert math.isclose(T.DATA[app]["contact"] + lead, rec["contact_s"])
        if is_serve:
            rec.update(release_frame=RELEASE, release_s=(RELEASE - 1) / FPS)
            assert math.isclose(T.DATA[app]["release"] + lead, rec["release_s"])
        else:
            rec.update(retreat_m=STROKES[name][1], advance_m=STROKES[name][2])
        root_positions = []
        plants = [[], []]
        for half_step in range((end - 1) * 2 + 1):
            frame = 1 + half_step / 2
            t = (frame - 1) / FPS
            scene.frame_set(int(frame), subframe=frame % 1)
            matrix = R.held_bat(rig, grip)
            w = serve(name, t) if is_serve else stroke(name, t)
            if frame.is_integer():
                axis = matrix.to_3x3() @ Vector((0, 0, 1))
                rec["direction_error_deg"] = max(rec["direction_error_deg"], math.degrees(axis.angle(w["axis"][T.RIGHT])))
            root_positions.append(rig.pose.bones["Root"].head.copy())
            for i, side in enumerate(("l", "r")):
                ankle = w["ankles"][i]
                actual = rig.pose.bones["foot_" + side].head.copy()
                plants[i].append((ankle, actual))
            if frame == 1:
                first = R.snapshot(rig)
            if frame == hit:
                rec["contact_unity_m"] = [round(v, 3) for v in R.unity(matrix @ R.BAT_CENTRE)]
                rec["app_contact_unity_m"] = [round(v, 3) for v in R.unity(w["bat"])]
            if is_serve and frame == RELEASE:
                palm = R.palm_point(rig) + Vector((0, 0, .02))
                rec["release_unity_m"] = [round(v, 3) for v in R.unity(palm)]
            if frame == end:
                last = R.snapshot(rig)
            overlap(rig, mesh, bat, matrix, rec, frame)
        rec["seam"] = R.difference(first, last)
        rec["first_vs_ready"] = R.difference(first, ready)
        rec["last_vs_ready"] = R.difference(last, ready)
        rec["root_drift_m"] = R.foot_diameter(root_positions)
        # Compare actual horizontal ankle drift over every contiguous stationary
        # footprint. An intentional heel lift/pivot keeps the same XY anchor.
        for side, samples in zip(("l", "r"), plants):
            segments = [[]]
            anchor = samples[0][0].xy
            for target, actual in samples:
                if (target.xy - anchor).length > .0001:
                    anchor = target.xy
                    segments.append([])
                segments[-1].append(actual.xy)
            rec.setdefault("planted_drift_m", {})[side] = max(map(R.foot_diameter, segments))
        report[name] = rec

    qa = R.qa_body(mesh)
    verify_exports(report)
    (REVIEW / "checks.json").write_text(json.dumps(report, indent=1) + "\n")
    for name, rec in report.items():
        print(name, rec)
    print("MEMBER GAME QA", qa)
    failures = [name for name, rec in report.items() if not meets_limits(name, rec)]
    if failures:
        raise ValueError(f"Clips outside limits: {failures}")


def meets_limits(name, rec):
    contact_x, contact_y, contact_z = rec["contact_unity_m"]
    if name in SERVES:
        contact_position = contact_z < EDGE and rec["release_unity_m"][2] < EDGE
    elif name.endswith(("Push", "Flick", "Block")):
        contact_position = contact_z >= EDGE and contact_y > .76 and abs(contact_x) < .7625
    elif name.endswith(("Chop", "Lob")):
        contact_position = contact_z < EDGE - .8
    else:
        contact_position = True
    return (contact_position and rec["body_in_table"] == rec["bat_in_table"] == 0
            and rec["root_drift_m"] < 1e-5 and max(rec["planted_drift_m"].values()) < .01
            and max(rec[k]["rotation_deg"] for k in ("seam", "first_vs_ready", "last_vs_ready")) < 1)


def verify_exports(report):
    baseline, reference_first = None, None
    for name in ("TT_Rally_Drive", *NAMES):
        bpy.ops.wm.read_homefile(use_empty=True)
        scene = bpy.context.scene
        scene.render.fps = FPS
        path = EXPORT / f"Member_A@{name}.fbx"
        bpy.ops.import_scene.fbx(filepath=str(path), use_anim=True)
        rig, = (ob for ob in scene.objects if ob.type == "ARMATURE")
        action, = bpy.data.actions
        bones = {b.name: b.parent.name if b.parent else None for b in rig.data.bones}
        assign(rig, action)
        first, last = map(round, action.frame_range)
        scene.frame_set(first)
        start = R.snapshot(rig)
        if baseline is None:
            baseline, reference_first = bones, start
            continue
        scene.frame_set(last)
        end = R.snapshot(rig)
        fps = R.fbx_header_fps(path)
        assert action.name.endswith(name) and last - first == report[name]["frames"] - 1 and fps == FPS
        assert bones == baseline and not any(ob.type == "MESH" for ob in scene.objects)
        first_diff = R.difference(reference_first, start)
        last_diff = R.difference(reference_first, end)
        assert max(first_diff["rotation_deg"], last_diff["rotation_deg"]) < 1
        rec = report[name]
        scene.frame_set(first + rec["contact_frame"] - 1)
        matrix = R.held_bat(rig, R.bat_grip(rig))
        contact = R.unity(matrix @ R.BAT_CENTRE)
        error = math.dist(rec["contact_unity_m"], contact)
        assert error < .001, (name, rec["contact_unity_m"], contact)
        rec["bytes"] = path.stat().st_size
        rec["fbx"] = dict(fps=fps, action=action.name, action_count=1, bones=len(bones),
                          hierarchy_matches_rally=True, frames=[first, last],
                          duration_s=(last - first) / fps, first_vs_drive=first_diff, last_vs_drive=last_diff,
                          contact_readback_error_m=error)


def render():
    bpy.ops.wm.open_mainfile(filepath=str(BLEND))
    rig = bpy.data.objects["Member_A"]
    bat, grip, camera = R.bat_mesh(), R.bat_grip(rig), R.review_camera(226, 236)
    scene = bpy.context.scene
    R.box("Floor", (0, -.8, -.028), (5, 6, .05), (.22, .265, .275))
    R.box("Table top", (0, -EDGE - 1.37, .737), (1.525, 2.74, .046), (.035, .19, .31))
    R.box("End line", (0, -EDGE - .008, .761), (1.5, .017, .002), (.86, .88, .82))
    R.box("Net", (0, -EDGE - 1.37, .835), (1.575, .007, .1525), (.08, .11, .15))
    bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=8, radius=.020)
    ball = bpy.context.object
    material = bpy.data.materials.new("Ball")
    material.diffuse_color = (.98, .60, .12, 1)
    ball.data.materials.append(material)

    for name in ARGS[1:] or NAMES:
        assign(rig, bpy.data.actions[name])
        is_serve = name in SERVES
        deep = name.endswith(("Lob", "Chop"))
        scale = 2.75 if deep else 2.5 if is_serve else 2.22
        views = {"front": ((1.25, -5, 2.25), (.08, .05 if deep else -.15, 1.03 if is_serve else .86), scale),
                 "side": ((-4.8, .26, 1.75), (0, .24 if deep else -.12, 1.03 if is_serve else .87), scale)}
        frames = [1, 9, 16, 29, 34, 43, 48, 51, 55, 62, 70] if is_serve else [1, 9, 15, 19, 22, 25, 29, 35, 41]
        hit = SERVE_HIT if is_serve else HIT
        notes = {hit: "contact"}
        scene.frame_set(hit)
        contact = R.held_bat(rig, grip) @ R.BAT_CENTRE
        if is_serve:
            notes[RELEASE] = "release"
            scene.frame_set(RELEASE)
            origin = R.palm_point(rig) + Vector((0, 0, .02))

        def stage(view, frame):
            scene.frame_set(frame)
            bat.matrix_world = R.held_bat(rig, grip)
            R.grip_preview(rig, bat.matrix_world.copy())
            ball.hide_render = not (16 <= frame <= hit if is_serve else frame == hit)
            if not ball.hide_render:
                if not is_serve:
                    ball.location = contact
                elif frame <= RELEASE:
                    ball.location = R.palm_point(rig) + Vector((0, 0, .02))
                else:
                    t = (frame - RELEASE) / FPS
                    ball.location = origin.lerp(contact, (frame - RELEASE) / (hit - RELEASE))
                    ball.location.z += toss_height(name, t)
            R.camera_view(camera, *views[view])
        R.sheet(REVIEW, name, frames, list(views), stage, notes)


def main():
    if not ARGS:
        build()
    elif ARGS[0] == "--render" and all(name in NAMES for name in ARGS[1:]):
        render()
    elif ARGS == ["--check"]:
        check()
    else:
        raise ValueError("Use --render [clip ...] or --check")


if __name__ == "__main__":
    run_and_exit(main)
