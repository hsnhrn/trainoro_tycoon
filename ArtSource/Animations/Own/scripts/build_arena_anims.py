"""ANIM-010 / MATCH-006: the coach at the barrier (call, time-out sign). Headless: builds, checks and renders a sheet."""
import json
from pathlib import Path
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import build_coach_anims as coach

import bpy
from mathutils import Quaternion, Vector

rally, room = coach.rally, coach.room
gate, scalar = coach.gate, coach.scalar
BLEND = coach.OUT / "ArenaAnims.blend"
REVIEW = coach.OUT / "review/ANIM-010"
CUP = {**{digit: (10, 22, 26) for digit in room.DIGITS}, "thumb": (6, 10, 14), "thumb_pose": "beside"}
# name: seconds, frames shown on the sheet
CLIPS = {"TT_Coach_Call": (1.8, {1: "Idle", 10: "Hands up", 17: "Call", 24: "Again", 33: "Down", 46: "Idle"}),
         "TT_Coach_TimeOut": (2.2, {1: "Idle", 11: "Hands meet", 18: "T", 30: "T", 44: "Down", 56: "Idle"})}


def hand(c, side, wrist, fingers, palm, shape, amount, pole):
    """Coach.left for either hand."""
    if amount <= 0:
        return
    rig, name = c.rig, f"hand_{side}"
    bone = c.bones[name]
    neutral = bone.matrix.copy()
    local = {b.name: b.rotation_quaternion.copy() for b in c.bones
             if b.name.endswith("_" + side) and b.name.startswith(room.DIGITS)}
    ff, _, pp, *_ = rally.hand_anatomy(rig, side)
    goal = (coach.basis(Vector(fingers), Vector(palm)) @ coach.basis(ff, pp).inverted()).to_quaternion()
    room.solve_chain(rig, c.base, f"upperarm_{side}", f"lowerarm_{side}", neutral.translation.lerp(Vector(wrist), amount),
                     c.arm_poles[side].lerp(Vector(pole), amount))
    rally.set_rotation(rig, name, neutral.to_quaternion().slerp(goal, amount))
    coach.bend_fingers(rig, side, shape)
    for n, rotation in local.items():
        b = c.bones[n]
        b.rotation_quaternion = rotation.slerp(b.rotation_quaternion, amount)
    rally.update()


def call(c, t, length):
    amount = gate(t, .40, 1.15, length)
    shout = scalar(t, (.36, 0), (.52, 1), (.72, .3), (.88, 1), (1.12, .2), (1.4, 0))
    c.body(-.012 * amount, 7 * amount + 4 * shout, shift=(0, -.02 * amount))
    c.look(2 * amount - 5 * shout)
    mouth = c.bones["head"].head + Vector((0, -.135, .035))
    for side, s in (("l", 1), ("r", -1)):
        fingers = Vector((-.10 * s, -.42, .90)).normalized()
        wrist = mouth + Vector((.080 * s, .0, -.105)) - fingers * .075
        hand(c, side, wrist, fingers, (-s, -.10, 0), CUP, amount, (.80 * s, -.10, -.80))


def timeout(c, t, length):
    amount = gate(t, .52, 1.55, length)
    tap = scalar(t, (.50, .05), (.64, 0), (.80, .035), (.94, 0), (length, 0))
    c.body(-.006 * amount, 3 * amount, shift=(0, -.012 * amount))
    c.look(5 * amount)
    hand(c, "r", (-.015, -.36, 1.105), (0, -.05, 1), (1, 0, 0), coach.OPEN, amount, (-.80, .10, -.75))
    hand(c, "l", (.075, -.36, 1.278 + tap), (-1, 0, 0), (0, 0, -1), coach.OPEN, amount, (.95, .10, -.35))


def pose(c, name, f):
    c.reset()
    length = CLIPS[name][0]
    if f in (1, coach.frame(length)):
        return
    (call if name.endswith("Call") else timeout)(c, (f - 1) / coach.FPS, length)


def main():
    idle_pose, idle_rest, metadata = coach.import_idle()
    rig, mesh = coach.load_member()
    scene = bpy.context.scene
    scene.render.fps = coach.FPS
    c = coach.Coach(rig, idle_pose, idle_rest)
    result = {}
    for name, (length, _) in CLIPS.items():
        frames = coach.frame(length)
        action = rally.make_action(rig, name, frames, False, lambda f: pose(c, name, f))
        rally.export(rig, action, frames)
        # The feet stay where they are, and the clip starts and ends in the same pose.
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
    mesh.data.materials.append(room.material("Coach preview", (.34, .55, .74)))
    views = {"front": ((1.2, -4.6, 1.5), (0, -.15, 1.22), 1.05), "side": ((4.8, -.9, 1.5), (0, -.15, 1.22), 1.05)}
    for name, (_, notes) in CLIPS.items():
        rally.assign(rig, bpy.data.actions[name])

        def stage(view, f):
            rally.camera_view(camera, *views[view])
            rally.update()
        rally.sheet(REVIEW, name, list(notes), list(views), stage, notes)


if __name__ == "__main__":
    rally.run_and_exit(main)
