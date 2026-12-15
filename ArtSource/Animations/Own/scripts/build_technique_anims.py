"""ANIM-004: table tennis technique copied from the user's Trainoro app, put on the game's skeleton.

Input: ../technique/trainoro_strokes.json (export_trainoro_poses.py). Every limb takes the app's direction, every
elbow its hinge, the right hand the app's racket direction and face; the legs stand on the app's footprints.
Run headless: blender -b -P build_technique_anims.py            -> FBX clips + TechniqueAnims.blend + checks
              blender -b -P build_technique_anims.py -- --render -> contact sheets
"""
import json, math, sys
from pathlib import Path

import bpy
from mathutils import Matrix, Quaternion, Vector

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import build_rally_anims as R
from build_changing_anims import assign, box_intersections
from build_furniture import run_and_exit

OUT = R.OUT
DATA = json.loads((OUT / "technique/trainoro_strokes.json").read_text())
REVIEW = OUT / "review/ANIM-004"
BLEND = OUT / "TechniqueAnims.blend"
FPS, EDGE = 25, R.EDGE
BACK = -.05  # the feet's middle stands this far behind the root, so the bat meets the ball over the end line
# clip: app movement. Every clip starts and ends in the app's ready position.
STROKES = {"TT_Rally_Drive": "fhDrive", "TT_Rally_Backhand": "bhDrive", "TT_Rally_Smash": "fhSmash"}
# Metres a stroke steps back from the table for its swing (and in again after it).
RETREAT = {"TT_Rally_Drive": 0, "TT_Rally_Backhand": .10, "TT_Rally_Smash": .30}
SERVE, IDLE = "TT_Serve", "TT_Ready_Idle"
SERVE_ID = "srv_fh_pendulum_backspin"
# The serve: step over to the backhand corner, serve sideways on, step back for the next ball.
SERVE_LEAD, SERVE_END, SERVE_CONTACT_X, SERVE_CONTACT_Z = .60, 2.76, .10, EDGE - .30
SERVE_HIT, SERVE_RELEASE = SERVE_LEAD + 1.40, SERVE_LEAD + .72
LENGTH = {**{k: 1.6 for k in STROKES}, SERVE: SERVE_END, IDLE: 2.4}
LEFT, RIGHT = 0, 1
SIDES = (("l", LEFT, 1), ("r", RIGHT, -1))
DIRECTIONS = ("axis", "palm", "elbowAxis")


def B(p):
    """The app's axes (X left, Y up, Z to the table) to the rig's (X left, -Y to the table, Z up)."""
    return Vector((p[0], -p[2], p[1]))


def frame_of(raw, shift=Vector((0, 0, 0))):
    out = {}
    for key, value in raw.items():
        pair = isinstance(value[0], list)
        vs = [B(v) for v in value] if pair else [B(value)]
        if key not in DIRECTIONS:
            vs = [v + shift for v in vs]
        out[key] = vs if pair else vs[0]
    return out


def mix(a, b, u):
    out = {}
    for key, value in a.items():
        if isinstance(value, list):
            out[key] = [p.lerp(q, u) for p, q in zip(value, b[key])]
            if key in DIRECTIONS:
                out[key] = [v.normalized() for v in out[key]]
        else:
            out[key] = value.lerp(b[key], u)
    return out


def sample(key, t, shift):
    frames = DATA[key]["frames"]
    x = max(0., min(len(frames) - 1., t * FPS))
    i = min(int(x), len(frames) - 2)
    return mix(frame_of(frames[i], shift), frame_of(frames[i + 1], shift), x - i)


READY = frame_of(DATA["ready"]["frames"][0], Vector((0, -BACK, 0)))


def stepped(a, b, t, start, end, first):
    """From stance a to b in two steps, the foot `first` leading; the body travels with them."""
    u = R.smooth((t - start) / (end - start))
    out = mix(a, b, u)
    half = (end - start) * .55
    for foot in (LEFT, RIGHT):
        s = start if foot == first else end - half
        k = R.smooth((t - s) / half)
        for key in ("ankles", "toes"):
            out[key][foot] = a[key][foot].lerp(b[key][foot], k) + Vector((0, 0, .07 * math.sin(math.pi * k)))
    return out


def serve_shift():
    hit = frame_of(DATA[SERVE_ID]["frames"][round(DATA[SERVE_ID]["contact"] * FPS)])
    return Vector((SERVE_CONTACT_X - hit["bat"].x, -SERVE_CONTACT_Z - hit["bat"].y, 0))


def wanted(name, t):
    if name == IDLE:
        a = math.tau * t / LENGTH[IDLE]
        out = mix(READY, READY, 0)
        # Never still: the weight goes from foot to foot, the knees give twice as often.
        sway = Vector((.030 * math.sin(a), 0, -.014 * (1 - math.cos(2 * a)) * .5))
        for key in ("hips", "shoulders", "elbows", "wrists"):
            out[key] = [p + sway for p in out[key]]
        for key in ("head", "nose"):
            out[key] = out[key] + sway
        return out
    if name in STROKES:
        def away(s):
            return Vector((0, -BACK + RETREAT[name] * R.smooth((s - .1) / .45) * R.smooth((1.5 - s) / .4), 0))
        out = sample(STROKES[name], t, away(t))
        before = sample(STROKES[name], t - .04, away(t - .04))
        for foot in (LEFT, RIGHT):  # a foot that moves is off the floor: the small hop into the stroke
            move = out["ankles"][foot] - before["ankles"][foot]
            lift = Vector((0, 0, .035 * min(1, Vector((move.x, move.y)).length / .04 / .5)))
            for key in ("ankles", "toes"):
                out[key][foot] = out[key][foot] + lift
        return out
    shift = serve_shift()
    end = SERVE_LEAD + 1.72
    if t <= SERVE_LEAD:
        return stepped(READY, sample(SERVE_ID, 0, shift), t, .04, SERVE_LEAD, LEFT)
    if t <= SERVE_HIT + .24:
        return sample(SERVE_ID, t - SERVE_LEAD, shift)
    now = sample(SERVE_ID, min(t - SERVE_LEAD, 1.64), shift)
    for key in ("ankles", "toes"):  # its feet as they were at the follow-through; the steps carry them from there
        now[key] = sample(SERVE_ID, 1.64, shift)[key]
    out = stepped(now, READY, t, SERVE_HIT + .24, SERVE_END - .08, RIGHT)
    # Stepping round, the body stays back from the table edge (the free hand would cross it).
    back = Vector((0, .14 * math.sin(math.pi * R.smooth((t - SERVE_HIT - .2) / (SERVE_END - SERVE_HIT - .2))), 0))
    for key, value in out.items():
        if key not in DIRECTIONS + ("ankles", "toes"):
            out[key] = [p + back for p in value] if isinstance(value, list) else value + back
    return out


def basis(x, y):
    """A right-handed frame whose first axis is x and whose second lies towards y."""
    x = x.normalized()
    y = (y - x * y.dot(x)).normalized()
    return Matrix((x, y, x.cross(y))).transposed()


def twist_angle(q, axis):
    return 2 * math.atan2(Vector((q.x, q.y, q.z)).dot(axis), q.w)


class Rig:
    def __init__(self, rig, grip):
        self.rig, self.grip = rig, grip
        bones = rig.data.bones
        self.rest = {b.name: b.matrix_local.copy() for b in bones}
        self.q = {n: m.to_quaternion() for n, m in self.rest.items()}
        self.at = {n: m.translation.copy() for n, m in self.rest.items()}
        self.fingers = {b.name: b.matrix_basis.copy() for b in rig.pose.bones}
        self.ankle = self.at["foot_l"].z
        leg = (self.at["calf_l"] - self.at["thigh_l"]).length + (self.at["foot_l"] - self.at["calf_l"]).length
        self.scale = leg / (.49 * 1.75)  # only for the height of the hips

    def turn(self, name, delta):
        R.set_rotation(self.rig, name, delta @ self.q[name])

    def apply(self, w, look, hold):
        rig, pb = self.rig, self.rig.pose.bones
        for bone in pb:
            bone.matrix_basis = self.fingers[bone.name]
        R.update()
        neck = (w["shoulders"][0] + w["shoulders"][1]) * .5
        root = (w["hips"][0] + w["hips"][1]) * .5
        spine = (neck - root).normalized()
        chest = basis(spine, w["shoulders"][0] - w["shoulders"][1])
        hip_line = w["hips"][0] - w["hips"][1]
        pelvis = basis(Vector((0, 0, 1)).lerp(spine, .85), hip_line)
        upright = basis(Vector((0, 0, 1)), Vector((1, 0, 0))).inverted()
        chest, pelvis = (chest @ upright).to_quaternion(), (pelvis @ upright).to_quaternion()
        if chest.dot(pelvis) < 0:
            chest.negate()
        bone = pb["pelvis"]
        pose = (pelvis @ self.q["pelvis"]).to_matrix().to_4x4()
        joint = (self.at["thigh_l"] + self.at["thigh_r"]) * .5
        height = (root.z - .035 * 1.75) * self.scale + self.ankle
        pose.translation = Vector((root.x, root.y, height)) + pelvis @ (self.at["pelvis"] - joint)
        bone.matrix = pose
        R.update()
        for name, u in (("spine_01", .45), ("spine_02", .8), ("spine_03", 1), ("clavicle_l", 1), ("clavicle_r", 1)):
            self.turn(name, pelvis.slerp(chest, u))
        self.legs(w)
        for side, i, sign in SIDES:
            self.arm(w, side, i, sign, hold)
        # The eyes follow the ball, as far as the neck lets them.
        eye = pb["head"].head + Vector((0, 0, .08))
        to = (look - eye).normalized()
        front = (chest @ Vector((0, -1, 0)))
        yaw = math.atan2(front.x, -front.y)
        turn = (math.atan2(to.x, -to.y) - yaw + math.pi) % math.tau - math.pi
        yaw += max(-1.15, min(1.15, turn))
        pitch = max(-.5, min(.45, math.asin(to.z)))
        gaze = Quaternion((0, 0, 1), yaw) @ Quaternion((1, 0, 0), -pitch)
        if gaze.dot(chest) < 0:
            gaze.negate()
        self.turn("neck_01", chest.slerp(gaze, .5))
        self.turn("head", gaze)

    def legs(self, w):
        pb = self.rig.pose.bones
        targets = {}
        excess = 0
        for side, i, sign in SIDES:
            p = w["ankles"][i]
            targets[side] = Vector((p.x, p.y, p.z - .035 * 1.75 + self.ankle))
            thigh, calf = pb["thigh_" + side], pb["calf_" + side]
            leg = thigh.head - targets[side]
            reach = (thigh.length + calf.length) * .995
            excess = max(excess, leg.z - math.sqrt(max(0, reach * reach - leg.x ** 2 - leg.y ** 2)))
        if excess > 0:
            pose = pb["pelvis"].matrix.copy()
            pose.translation.z -= excess
            pb["pelvis"].matrix = pose
            R.update()
        for side, i, sign in SIDES:
            hip, ankle = w["hips"][i], w["ankles"][i]
            line = (ankle - hip).normalized()
            pole = w["knees"][i] - hip
            pole = (pole - line * pole.dot(line)).normalized()
            toe = w["toes"][i] - ankle
            out = Vector((toe.x, toe.y, 0)).normalized()
            upright = basis(Vector((0, 0, 1)), Vector((0, -1, 0))).inverted()
            yawed = (basis(Vector((0, 0, 1)), out) @ upright).to_quaternion()
            self.limb("thigh_" + side, "calf_" + side, targets[side], pole, Vector((0, -1, 0)), "foot_" + side)
            pitch = math.atan2(-toe.z, math.hypot(toe.x, toe.y)) - math.radians(22.9)
            foot = Quaternion(Vector((0, 0, 1)).cross(out), pitch) @ yawed
            self.turn("foot_" + side, foot)
            self.turn("ball_" + side, yawed if pitch > 0 else foot)

    def limb(self, upper, lower, target, pole, rest_pole, end):
        """Two bones to a target, bending towards the pole; the roll follows the pole too."""
        pb = self.rig.pose.bones
        a, b = pb[upper], pb[lower]
        start = a.head.copy()
        axis = target - start
        l1, l2 = a.length, b.length
        d = max(abs(l1 - l2) + 1e-4, min(l1 + l2 - 1e-4, axis.length))
        axis.normalize()
        pole = (pole - axis * pole.dot(axis)).normalized()
        along = (l1 * l1 - l2 * l2 + d * d) / (2 * d)
        knee = start + axis * along + pole * math.sqrt(max(0, l1 * l1 - along * along))
        for name, frm, to, child in ((upper, start, knee, lower), (lower, knee, start + axis * d, end)):
            rest = basis(self.at[child] - self.at[name], rest_pole)
            self.turn(name, (basis(to - frm, pole) @ rest.inverted()).to_quaternion())

    def arm(self, w, side, i, sign, hold):
        pb = self.rig.pose.bones
        upper, lower, hand = (n + "_" + side for n in ("upperarm", "lowerarm", "hand"))
        u = (w["elbows"][i] - w["shoulders"][i]).normalized()
        f = (w["wrists"][i] - w["elbows"][i]).normalized()
        hinge = w["elbowAxis"][i].normalized()
        front = Vector((0, -1, 0))
        rest_u, rest_f = self.at[lower] - self.at[upper], self.at[hand] - self.at[lower]
        rest_hinge = rest_u.cross(front)
        self.turn(upper, (basis(u, hinge) @ basis(rest_u, rest_hinge).inverted()).to_quaternion())
        fore = (basis(f, hinge) @ basis(rest_f, rest_hinge).inverted()).to_quaternion()
        fingers, across, palm, *_ = R.hand_anatomy(self.rig, side)
        if side == "r":
            goal = R.axes(w["axis"][i], w["palm"][i]).to_quaternion() @ self.grip.to_quaternion().inverted()
        else:
            goal = (basis(w["axis"][i], w["palm"][i]) @ basis(fingers, palm).inverted()).to_quaternion()
        # The forearm's two bones share the roll of the hand: half of it is turned before the wrist.
        spin = goal @ (fore @ self.q[hand]).inverted()
        angle = (twist_angle(spin, f) + math.pi) % math.tau - math.pi
        self.turn(lower, Quaternion(f, angle * .55) @ fore)
        R.set_rotation(self.rig, hand, goal)
        if side == "l" and hold > 0:
            for digit in R.DIGITS:  # the ball lies on an open palm
                for k in range(1, 4):
                    bone = pb[f"{digit}_0{k}_l"]
                    bone.rotation_quaternion = bone.rotation_quaternion.slerp(Quaternion(), hold)
        R.update()


def looking(name, t, w):
    far = Vector((0, -EDGE - 1.6, 1.0))
    if name == IDLE:
        return far
    if name == SERVE:
        if t <= SERVE_HIT:
            u = R.smooth((t - .3) / .4)
            ball = w["ballPalm"].copy()
            if t > SERVE_RELEASE:
                s = t - SERVE_RELEASE
                ball.z = 1.05 + 9.81 * .5 * s * (SERVE_HIT - SERVE_RELEASE - s)
            return far.lerp(ball, u)
        return w["bat"].lerp(far, R.smooth((t - SERVE_HIT) / .25))
    c = DATA[STROKES[name]]["contact"]
    return far.lerp(w["bat"], .7 * R.smooth((t - c + .35) / .3) * R.smooth((c + .3 - t) / .25))


def pose(body, name, frame):
    t = (frame - 1) / FPS
    w = wanted(name, t)
    hold = R.smooth(t / .4) * R.smooth((SERVE_HIT - t) / .3) if name == SERVE else 0
    body.apply(w, looking(name, t, w), hold)
    return w


def build():
    REVIEW.mkdir(parents=True, exist_ok=True)
    rig, mesh, reference = R.load()
    bat = R.bat_mesh()
    grip = R.bat_grip(rig)
    for b in rig.pose.bones:
        b.rotation_mode = "QUATERNION"
    body = Rig(rig, grip)
    report = {}
    slab = ((-.7625, -EDGE - 2.74, .714), (.7625, -EDGE, .76))
    scene = bpy.context.scene
    actions = {}
    for name, seconds in LENGTH.items():
        end = round(seconds * FPS) + 1
        action = actions[name] = R.make_action(rig, name, end, name != SERVE, lambda f: pose(body, name, f))
        hit = round((SERVE_HIT if name == SERVE else .84) * FPS) + 1
        rec = dict(frames=end, body_in_table=0, bat_in_table=0, lowest_toe_m=1., direction_error_deg=0.)
        for f in range(1, end + 1):
            scene.frame_set(f)
            matrix = R.held_bat(rig, grip)
            evaluated = mesh.evaluated_get(bpy.context.evaluated_depsgraph_get())
            m = evaluated.to_mesh()
            n = box_intersections(m, *slab)
            if n:
                rec["body_in_table"] += n
                rec.setdefault("body_frames", []).append(f)
            rec["lowest_toe_m"] = min(rec["lowest_toe_m"], min(v.co.z for v in m.vertices))
            evaluated.to_mesh_clear()
            copy = bat.data.copy()
            copy.transform(matrix)
            n = box_intersections(copy, *slab)
            if n:
                rec["bat_in_table"] += n
                rec.setdefault("bat_frames", []).append(f)
            bpy.data.meshes.remove(copy)
            if f == 1:
                first = R.snapshot(rig)
            last = R.snapshot(rig)
            want = wanted(name, (f - 1) / FPS)["axis"][RIGHT]
            rec["direction_error_deg"] = max(rec["direction_error_deg"], math.degrees((matrix.to_3x3() @ Vector((0, 0, 1))).angle(want)))
            if name != IDLE and f == hit:
                rec["contact_unity_m"] = [round(v, 3) for v in R.unity(matrix @ R.BAT_CENTRE)]
                rec["contact_s"] = (f - 1) / FPS
                rec["app_contact_unity_m"] = [round(v, 3) for v in R.unity(wanted(name, (f - 1) / FPS)["bat"])]
            if name == SERVE and f == round(SERVE_RELEASE * FPS) + 1:
                rec["release_unity_m"] = [round(v, 3) for v in R.unity(R.palm_point(rig) + Vector((0, 0, .02)))]
        rec["seam"] = R.difference(first, last)
        if name == IDLE:
            ready = first
        report[name] = rec
        report[name]["bytes"] = R.export(rig, action, end).stat().st_size
        start = first
        rec["_first"] = start
    for rec in report.values():
        rec["first_vs_ready"] = R.difference(rec.pop("_first"), ready)
    bpy.data.actions.remove(reference)
    bpy.data.objects.remove(bat, do_unlink=True)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(BLEND))
    (REVIEW / "checks.json").write_text(json.dumps(report, indent=1) + "\n")
    print("REPORT", json.dumps(report))


def render():
    bpy.ops.wm.open_mainfile(filepath=str(BLEND))
    rig = bpy.data.objects["Member_A"]
    bat, grip, camera = R.bat_mesh(), R.bat_grip(rig), R.review_camera(300, 300)
    R.box("Floor", (0, -.8, -.028), (5, 6, .05), (.22, .265, .275))
    R.box("Table top", (0, -EDGE - 1.37, .737), (1.525, 2.74, .046), (.035, .19, .31))
    R.box("End line", (0, -EDGE - .008, .761), (1.5, .017, .002), (.86, .88, .82))
    R.box("Net", (0, -EDGE - 1.37, .835), (1.575, .007, .1525), (.08, .11, .15))
    frames = {"TT_Rally_Drive": [1, 12, 16, 20, 22, 25, 29, 36], "TT_Rally_Backhand": [1, 12, 16, 20, 22, 25, 29, 36],
              "TT_Rally_Smash": [1, 12, 16, 20, 22, 25, 29, 36], SERVE: [1, 8, 16, 34, 44, 48, 51, 53, 58, 63, 70], IDLE: [1, 16, 31, 46]}
    views = {"front": ((1.1, -4.5, 2.2), (.1, -.15, .85), 2.1), "side": ((-4.3, -.4, 1.6), (0, -.2, .85), 2.1)}
    for name, shown in frames.items():
        assign(rig, bpy.data.actions[name])

        def stage(view, frame):
            bpy.context.scene.frame_set(frame)
            bat.matrix_world = R.held_bat(rig, grip)
            R.grip_preview(rig, bat.matrix_world.copy())
            R.camera_view(camera, *views[view])
        R.sheet(REVIEW, name, shown, list(views), stage)


if __name__ == "__main__":
    run_and_exit(render if "--render" in sys.argv else build)
