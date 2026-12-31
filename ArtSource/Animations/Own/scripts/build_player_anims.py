"""ANIM-011 / KI-217: the player listens at the barrier, fist pump, disappointed, match won, match lost.

Made like the coach's clips (standing, bat in the right hand); they replace TT_Match_FistPump, Frustrated, WinCelebrate,
LossStand, TowelWipe and the old TT_Player_Listen. No hand touches the body: it would miss on other bodies.
Headless: builds, checks and renders a sheet per clip."""
import json
from pathlib import Path
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import build_coach_anims as coach

import bpy
from mathutils import Matrix, Vector

rally, room = coach.rally, coach.room
gate, scalar, position = coach.gate, coach.scalar, coach.position
BLEND = coach.OUT / "PlayerAnims.blend"
REVIEW = coach.OUT / "review/ANIM-011"
LOOSE = coach.RELAXED
FIST = {**{digit: coach.FIST for digit in room.DIGITS}, "thumb": (0, 0, 0), "thumb_pose": "over"}
# name: seconds, frames shown on the sheet
CLIPS = {
    "TT_Player_Stand": (4.0, {1: "Stand", 24: "Nod", 40: "Up", 58: "Shift", 69: "Nod", 88: "Settle"}),
    "TT_Player_Pump": (1.2, {1: "Stand", 6: "Up", 10: "Top", 14: "Pull", 20: "Hold", 27: "Down"}),
    "TT_Player_Down": (1.4, {1: "Stand", 8: "Drop", 13: "Palm", 20: "Palm", 27: "Lower", 32: "Up"}),
    "TT_Player_Win": (2.0, {1: "Stand", 8: "Lift", 14: "Up", 24: "Up", 36: "Up", 45: "Lower"}),
    "TT_Player_Loss": (2.0, {1: "Stand", 10: "Drop", 20: "Down", 28: "Shake", 38: "Down", 46: "Up"}),
}


def stand(c):
    """The coach's idle with the feet under the hips and nearly straight legs."""
    rig = c.rig
    reference = c.base
    feet = {"l": Vector((.125, -.035, 0)), "r": Vector((-.125, .035, 0))}
    leg = sum(rig.pose.bones[n].bone.length for n in ("thigh_l", "calf_l"))
    pelvis = c.bones["pelvis"]
    ankle = reference["foot_l"].translation.z
    hip = c.bones["thigh_l"].head.z - pelvis.head.z
    room.move_bone(rig, "pelvis", Vector((0, .0, ankle + leg * .985 - hip)), pelvis.matrix.to_quaternion())
    for side, s in (("l", 1), ("r", -1)):
        foot = f"foot_{side}"
        target = feet[side].copy()
        target.z = reference[foot].translation.z
        room.solve_chain(rig, reference, f"thigh_{side}", f"calf_{side}", target, Vector((.18 * s, -1, 0)))
        toe = c.rest[f"ball_{side}"].translation - c.rest[foot].translation
        yaw = coach.math.degrees(toe.xy.angle_signed(Vector((.20 * s, -1)))) * -1
        for name in (foot, f"ball_{side}"):
            rally.set_rotation(rig, name, room.rz(yaw) @ c.rest[name].to_quaternion())
    rally.update()
    c.base = rally.snapshot(rig)
    c.local = {b.name: b.matrix_basis.copy() for b in c.bones}
    c.poles = {s: rally.reference_pole(c.base, f"thigh_{s}", f"calf_{s}", f"foot_{s}") for s in coach.SIDES}
    # Both arms hang loosely beside the body, elbows a little bent.
    rig_arm = {"l": 1, "r": -1}
    for side, s in rig_arm.items():
        shoulder = c.bones[f"upperarm_{side}"].head.copy()
        reach = c.bones[f"upperarm_{side}"].bone.length + c.bones[f"lowerarm_{side}"].bone.length
        wrist = shoulder + Vector((.17 * s, -.10, -.95)).normalized() * reach * .965
        if side == "l":
            c.left(wrist, (.06, -.16, -1), (-1, -.10, 0), LOOSE, 1, pole=(.55, .75, 0))
        else:
            hand = c.bones["hand_r"].matrix.to_quaternion()
            fore = c.bones["lowerarm_r"].matrix.to_quaternion()
            room.solve_chain(rig, c.base, "upperarm_r", "lowerarm_r", wrist, Vector((-.55, .75, 0)))
            turned = c.bones["lowerarm_r"].matrix.to_quaternion() @ fore.inverted()
            rally.set_rotation(rig, "hand_r", turned @ hand)
        rally.update()
    c.base = rally.snapshot(rig)
    c.local = {b.name: b.matrix_basis.copy() for b in c.bones}
    c.arm_poles = {s: rally.reference_pole(c.base, f"upperarm_{s}", f"lowerarm_{s}", f"hand_{s}") for s in coach.SIDES}


def listen(c, t, length):
    amount = gate(t, .70, 3.3, length)
    shift = scalar(t, (0, 0), (1.0, .022), (1.7, .020), (2.5, -.020), (3.2, -.016), (length, 0))
    yaw = scalar(t, (0, 0), (1.0, 3), (1.8, 2), (2.6, -3), (length, 0))
    c.body(-.006 * amount, 3 * amount, yaw * .5, yaw, shift=(shift, 0))
    nod = scalar(t, (0, 0), (.68, 0), (.92, 11), (1.16, 2), (1.40, 9), (1.70, 1), (2.45, 1), (2.72, 11), (3.05, 2), (length, 0))
    c.look(3 * amount + nod, yaw)


def pump(c, t, length):
    amount = gate(t, .28, .86, length)
    pull = scalar(t, (.30, 0), (.50, 1), (.86, .92), (length, .6))
    c.body(-.030 * amount * (.4 + .6 * pull), 7 * amount + 3 * pull * amount, chest=-6 * amount)
    wrist = Vector((.185, -.300, 1.300)).lerp(Vector((.215, -.255, 1.110)), pull)
    c.left(wrist, (-.10, -.30, 1), (-.25, 1, .25), FIST, amount, pole=(.55, .30, -.90))
    c.look(-3 * amount + 6 * pull * amount)


def down(c, t, length):
    amount = gate(t, .36, .84, length)
    head = gate(t, .30, .92, length)
    c.body(-.012 * amount, 6 * amount, chest=5 * amount)
    c.left((.315, -.235, 1.035), (.42, -.90, .10), (-.12, .05, 1), LOOSE, amount, pole=(.45, .55, -.75))
    c.look(24 * head, scalar(t, (.30, 0), (.55, -8), (.85, 8), (1.1, 0), (length, 0)))


def win(c, t, length):
    amount = gate(t, .46, 1.36, length)
    beat = scalar(t, (.40, 0), (.62, -.05), (.84, .015), (1.06, -.05), (1.28, .01), (length, 0))
    c.body(-.010 * amount, -4 * amount)
    c.left((.330, -.130, 1.640 + beat), (.08, -.10, 1), (-.45, -.85, 0), FIST, amount, pole=(1, -.20, -.35))
    c.right((-.385, -.150, 1.820 + beat), (-.16, -.12, 1), (0, -1, 0), amount, pole=(-1, -.20, -.35))
    c.look(-9 * amount)


def loss(c, t, length):
    amount = gate(t, .52, 1.40, length)
    c.body(-.014 * amount, 9 * amount, shift=(0, .010 * amount))
    c.look(27 * amount, scalar(t, (.6, 0), (.90, -9), (1.20, 9), (1.50, 0), (length, 0)))


POSES = {"TT_Player_Stand": listen, "TT_Player_Pump": pump, "TT_Player_Down": down, "TT_Player_Win": win, "TT_Player_Loss": loss}


def pose(c, name, f):
    c.reset()
    length = CLIPS[name][0]
    if f not in (1, coach.frame(length)):
        POSES[name](c, (f - 1) / coach.FPS, length)


def main():
    idle_pose, idle_rest, _ = coach.import_idle()
    rig, mesh = coach.load_member()
    scene = bpy.context.scene
    scene.render.fps = coach.FPS
    c = coach.Coach(rig, idle_pose, idle_rest)
    stand(c)
    result = {}
    for name, (length, _) in CLIPS.items():
        frames = coach.frame(length)
        action = rally.make_action(rig, name, frames, False, lambda f: pose(c, name, f))
        rally.export(rig, action, frames)
        rally.assign(rig, action)
        feet = []
        for f in range(1, frames + 1):
            scene.frame_set(f)
            feet.append([rig.pose.bones[f"foot_{s}"].head.copy() for s in "lr"])
        result[name] = dict(frames=frames, foot_slip_mm=round(1000 * max((a - b).length for row in feet for a, b in zip(row, feet[0])), 2))
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(BLEND))
    REVIEW.mkdir(parents=True, exist_ok=True)
    (REVIEW / "checks.json").write_text(json.dumps(result, indent=1) + "\n")
    print("CHECKS", result, flush=True)

    camera = rally.review_camera(300, 320)
    scene.display.shading.color_type = "MATERIAL"
    mesh.data.materials.clear()
    mesh.data.materials.append(room.material("Player preview", (.34, .55, .74)))
    views = {"front": ((1.6, -4.6, 1.5), (0, -.05, 1.0), 2.15), "side": ((4.8, -.9, 1.5), (0, -.05, 1.0), 2.15)}
    for name, (_, notes) in CLIPS.items():
        rally.assign(rig, bpy.data.actions[name])

        def stage(view, f):
            rally.camera_view(camera, *views[view])
            rally.update()
        rally.sheet(REVIEW, name, list(notes), list(views), stage, notes)


if __name__ == "__main__":
    rally.run_and_exit(main)
