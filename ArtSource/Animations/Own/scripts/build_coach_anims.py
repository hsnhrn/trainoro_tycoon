"""ANIM-006. Run headless without arguments to build, or pass -- --render / --check."""
import argparse
from dataclasses import dataclass
import hashlib
import json
import math
from pathlib import Path
import subprocess
import sys

import bpy
from bpy_extras.object_utils import world_to_camera_view
from io_scene_fbx import parse_fbx
from mathutils import Matrix, Quaternion, Vector

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
# The ANIM-001 loader parses its CLI on import. Keep coach options for our parser.
ARGS = []
if "--" in sys.argv:
    separator = sys.argv.index("--")
    ARGS = sys.argv[separator + 1:]
    del sys.argv[separator:]
import build_rally_anims as rally
import build_room_anims as room
from build_changing_anims import load_member
from build_technique_anims import basis, twist_angle

OUT = rally.OUT
EXPORT = OUT / "export"
BLEND = OUT / "CoachAnims.blend"
REVIEW = OUT / "review/ANIM-006"
FPS = rally.FPS
UP = Vector((0, 0, 1))
FRONT = Vector((0, -1, 0))
DOWN = -UP
SIDES = ("l", "r")
REFERENCES = ("TT_Rally_Drive", "TT_Ready_Idle", "TT_Serve")


@dataclass(frozen=True)
class Clip:
    length: float
    loop: bool
    keys: dict

    @property
    def frames(self):
        return frame(self.length)


def frame(seconds):
    return round(seconds * FPS) + 1


POINT_KEYS = dict(reach_s=.64, first_beat_s=.80, recoil_s=.92, second_beat_s=1.08, hold_start=1.20, hold_end=1.76)
CLIPS = {
    "PointHigh": Clip(2.4, False, POINT_KEYS),
    "PointMid": Clip(2.4, False, POINT_KEYS),
    "PointLow": Clip(2.4, False, POINT_KEYS),
    "ShowKnees": Clip(3.2, True, dict(first_tap_s=.92, rise_s=1.52, second_tap_s=2.24)),
    "ShowWaist": Clip(3.2, True, dict(backswing_s=.92, forward_s=1.96)),
    "ShowBlade": Clip(3.2, True, dict(present_s=.52, open_s=1.04, neutral_s=1.52, closed_s=2.08, reset_s=2.60)),
    "ShowReady": Clip(3.2, True, dict(backswing_s=.68, stroke_s=1.12, takeoff_s=1.36,
                                     apex_s=1.52, landing_s=1.68, ready_s=1.88)),
    "ShowToss": Clip(3.0, True, dict(palm_start_s=.84, release_s=1.24, top_hold_end_s=1.64)),
    "AdjustRacket": Clip(2.6, False, dict(grab_s=.92, turned_s=1.52, release_s=1.72)),
    "Approve": Clip(1.6, False, dict(thumb_up_s=.52, nod_s=.84, lower_s=1.12)),
    "Listen": Clip(4.0, True, dict(hip_s=.76, first_nod_s=1.24, second_nod_s=2.72)),
}
POINT_HEIGHTS = {"PointHigh": 1.20, "PointMid": .95, "PointLow": .45}
ADJUST = Vector((-.30, -.55, .95))


def clip_name(key):
    return "TT_Player_Listen" if key == "Listen" else f"TT_Coach_{key}"


def fbx_path(name):
    return EXPORT / f"Member_A@{name}.fbx"


def hashes():
    return {path.name: hashlib.sha256(path.read_bytes()).hexdigest() for path in sorted(EXPORT.glob("*.fbx"))
            if path.stem not in {f"Member_A@{clip_name(key)}" for key in CLIPS}}


def point_target(key):
    return Vector((0, -.90, POINT_HEIGHTS[key]))


def scalar(t, *keys):
    """Eased interpolation between explicitly timed poses."""
    for (a, x), (b, y) in zip(keys, keys[1:]):
        if t <= b:
            return x + (y - x) * rally.smooth((t - a) / (b - a))
    return keys[-1][1]


def position(t, *keys):
    return room.sample(keys, t)


def gate(t, attack, hold, end):
    return room.stage_gate(t, 0, attack, hold, end)


def import_idle():
    bpy.ops.wm.read_homefile(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(room.UAL))
    rig, = (obj for obj in bpy.context.scene.objects if obj.type == "ARMATURE")
    action, = (a for a in bpy.data.actions if a.name.split("|")[-1] == "Idle_Loop")
    rally.assign(rig, action)
    start = round(action.frame_range[0])
    bpy.context.scene.frame_set(start)
    # This FBX's armature-local forward is -Y, like Member_A. The object has a 180° heading.
    return (rally.snapshot(rig), {b.name: b.matrix_local.copy() for b in rig.data.bones},
            {"file": str(room.UAL.relative_to(rally.ART)), "action": action.name, "frame": start})


def bend_fingers(rig, side, shape):
    """Pose phalanges around the hand's anatomical flexion axis."""
    fingers, across, palm, *_ = rally.hand_anatomy(rig, side)
    hand = rig.pose.bones[f"hand_{side}"].matrix.to_quaternion()
    hand_bind = rig.data.bones[f"hand_{side}"].matrix_local.to_quaternion()
    for digit in room.DIGITS:
        curl = shape[digit]
        if digit == "thumb":
            # KI-213: joint directions (fingers, across, palm) of the thumb: beside the hand, laid over the curled
            # fingers, or standing off (thumb up).
            directions = [(fingers * f + across * a + palm * p).normalized() for f, a, p in THUMBS[shape.get("thumb_pose", "off")]]
        else:
            spread = {"index": .05, "middle": 0, "ring": -.06, "pinky": -.14}[digit]
            directions = [(fingers + across * spread).normalized()] * 3
        axis = (directions[0].cross(palm)).normalized()
        for i, (direction, flex) in enumerate(zip(directions, curl), 1):
            name = f"{digit}_0{i}_{side}"
            bind = rig.data.bones[name].matrix_local.to_quaternion()
            relative = hand_bind.inverted() @ bind
            source = relative @ Vector((0, 1, 0))
            wanted = Quaternion(axis, math.radians(flex)) @ direction
            rally.set_rotation(rig, name, hand @ source.rotation_difference(wanted) @ relative)


THUMBS = {
    "off": ((.40, .76, .20), (.52, .78, .12), (.50, .85, 0)),
    "beside": ((.74, .52, .34), (.88, .36, .26), (.95, .20, .20)),
    "over": ((.66, .40, .62), (.62, -.08, .78), (.34, -.74, .58)),
}
# Closed further than a real fist: Unity's Humanoid finger range takes about a quarter off.
FIST = (82, 178, 240)
POINT = dict(thumb=(0, 0, 0), thumb_pose="over", index=(0, 0, 0), middle=FIST, ring=FIST, pinky=FIST)
OPEN = {**{digit: (0, 2, 4) for digit in room.DIGITS}, "thumb_pose": "beside"}
RELAXED = {**{digit: (16, 34, 49) for digit in room.DIGITS}, "thumb": (4, 8, 12), "thumb_pose": "beside"}
THUMB = {**{digit: FIST for digit in room.DIGITS}, "thumb": (0, 0, 0)}
PINCH = dict(thumb=(32, 54, 65), index=(22, 58, 93), middle=(18, 52, 86), ring=FIST, pinky=FIST)


def index_ray(rig):
    bone = rig.pose.bones["index_03_l"]
    return bone.tail.copy(), (bone.tail - bone.head).normalized()


class Coach:
    def __init__(self, rig, idle_pose, idle_rest):
        self.rig = rig
        self.bones = rig.pose.bones
        self.rest = rally.snapshot(rig)
        self.grip = rally.bat_grip(rig)
        self.retarget_idle(idle_pose, idle_rest)
        self.idle = rally.snapshot(rig)
        self.standing_feet()
        # Reuse the game's preview grip as the baked anatomical grip. Keep it through every pose.
        for digit in room.DIGITS:
            for i in range(1, 4):
                name = f"{digit}_0{i}_r"
                self.bones[name].matrix_basis = Matrix.Identity(4)
        rally.update()
        rally.grip_preview(rig, rally.held_bat(rig, self.grip))
        self.base = rally.snapshot(rig)
        self.local = {b.name: b.matrix_basis.copy() for b in self.bones}
        self.poles = {s: rally.reference_pole(self.base, f"thigh_{s}", f"calf_{s}", f"foot_{s}") for s in SIDES}
        self.arm_poles = {s: rally.reference_pole(self.base, f"upperarm_{s}", f"lowerarm_{s}", f"hand_{s}") for s in SIDES}

    def retarget_idle(self, source, bind):
        """Transfer component rotations after aligning the A-pose arms to the UAL bind arms."""
        def source_key(name):
            return {"Root": "root", "head": "Head"}.get(name, name)

        for bone in self.bones:
            n = bone.name
            key = source_key(n)
            dst = self.rest[n].to_quaternion()
            src = source[key].to_quaternion()
            rest = bind[key].to_quaternion()
            y = Vector((0, 1, 0))
            if n.startswith(("upperarm_", "lowerarm_", "hand_")):
                dst = (dst @ y).rotation_difference(rest @ y) @ dst
            if n.startswith(room.DIGITS):
                # Transfer joint flexion in each digit's local frame.
                src = source[source_key(bone.parent.name)].to_quaternion().inverted() @ src
                rest = bind[source_key(bone.parent.name)].to_quaternion().inverted() @ rest
                bone.rotation_quaternion = rest.inverted() @ src
                rally.update()
            elif n != "Root":
                rally.set_rotation(self.rig, n, src @ rest.inverted() @ dst)

        # The rigs have different leg lengths and foot construction. Place each sole
        # on the original Member_A floor while preserving the reference stance.
        ground = min(self.bones[f"foot_{s}"].head.z for s in SIDES)
        shift = Vector((0, 0, self.rest["foot_l"].translation.z - ground))
        root = self.bones["Root"]
        root.location.z = -self.rest["Root"].translation.z
        rally.update()
        pelvis = self.bones["pelvis"]
        room.move_bone(self.rig, "pelvis", pelvis.head + shift, pelvis.matrix.to_quaternion())

    def standing_feet(self):
        # Keep the Idle weight bias while shortening its stagger and laying both
        # shoes flat. The shortened stride leaves space for the close-up correction.
        reference = rally.snapshot(self.rig)
        for side in SIDES:
            foot = f"foot_{side}"
            toes = f"ball_{side}"
            target = reference[foot].translation.copy()
            target.x *= .86
            target.y = target.y * .60 - .014
            target.z = self.rest[foot].translation.z
            pole = rally.reference_pole(reference, f"thigh_{side}", f"calf_{side}", foot)
            room.solve_chain(self.rig, reference, f"thigh_{side}", f"calf_{side}", target, pole)
            flat = (reference[toes].translation - reference[foot].translation).xy
            bind = (self.rest[toes].translation - self.rest[foot].translation).xy
            yaw = math.degrees(bind.angle_signed(flat)) * -.75
            for name in (foot, toes):
                rally.set_rotation(self.rig, name, room.rz(yaw) @ self.rest[name].to_quaternion())

    def reset(self):
        for bone in self.bones:
            bone.matrix_basis = self.local[bone.name]
        rally.update()

    def body(self, height=0, lean=0, hips=0, chest=0, shift=(0, 0), hop=0):
        pelvis = self.base["pelvis"]
        offset = Vector((*shift, height + hop))
        room.move_bone(self.rig, "pelvis", pelvis.translation + offset,
                       room.rz(hips) @ room.rx(lean * .45) @ pelvis.to_quaternion())
        for name, gain in (("spine_01", .38), ("spine_02", .72), ("spine_03", 1.0)):
            yaw = hips + (chest - hips) * gain
            rally.set_rotation(self.rig, name, room.rz(yaw) @ room.rx(lean * gain) @ self.base[name].to_quaternion())
        for side in SIDES:
            name = f"foot_{side}"
            rest = self.base[name]
            target = rest.translation + UP * hop
            pole = self.poles[side].lerp(FRONT, min(1., abs(height) * 5 + abs(hips) / 95))
            room.solve_chain(self.rig, self.base, f"thigh_{side}", f"calf_{side}", target, pole)
            for part in ("foot", "ball"):
                key = f"{part}_{side}"
                rally.set_rotation(self.rig, key, self.base[key].to_quaternion())

    def look(self, pitch, yaw=0):
        for name, gain in (("neck_01", .42), ("head", 1)):
            rally.set_rotation(self.rig, name, room.rz(yaw * gain) @ room.rx(pitch * gain)
                               @ self.base[name].to_quaternion())

    def left(self, wrist, fingers, palm, shape, amount, pole=(.82, .15, -.64), target=None):
        if amount <= 0:
            return
        hand = self.bones["hand_l"]
        neutral = hand.matrix.copy()
        local = {b.name: b.rotation_quaternion.copy() for b in self.bones if b.name.endswith("_l")
                 and b.name.startswith(room.DIGITS)}
        wrist = neutral.translation.lerp(Vector(wrist), amount)
        ff, _, pp, *_ = rally.hand_anatomy(self.rig, "l")
        hand_axes = basis(ff, pp).inverted()

        def aim(direction):
            goal = (basis(Vector(direction), Vector(palm)) @ hand_axes).to_quaternion()
            rally.set_rotation(self.rig, "hand_l", neutral.to_quaternion().slerp(goal, amount))

        # room IK with the Idle pole blended into each gesture's elbow direction.
        elbow = self.arm_poles["l"].lerp(Vector(pole), amount)
        room.solve_chain(self.rig, self.base, "upperarm_l", "lowerarm_l", wrist, elbow)
        aim(fingers)
        bend_fingers(self.rig, "l", shape)
        if target is not None:
            for _ in range(5):
                tip, _ = index_ray(self.rig)
                aim(target - tip)
        for name, rotation in local.items():
            b = self.bones[name]
            b.rotation_quaternion = rotation.slerp(b.rotation_quaternion, amount)
        rally.update()

    def right(self, centre, axis, normal, amount, pole=(-.84, .35, -.6)):
        if amount <= 0:
            return
        hand = self.bones["hand_r"]
        initial = hand.matrix.copy()
        bat = rally.axes(axis, normal)
        bat.translation = Vector(centre) - bat.to_3x3() @ rally.BAT_CENTRE
        target = bat @ self.grip.inverted()
        wrist = initial.translation.lerp(target.translation, amount)
        goal = initial.to_quaternion().slerp(target.to_quaternion(), amount)
        room.solve_chain(self.rig, self.base, "upperarm_r", "lowerarm_r", wrist,
                         self.arm_poles["r"].lerp(Vector(pole), amount))
        fore = self.bones["lowerarm_r"]
        line = (hand.head - fore.head).normalized()
        twist = twist_angle(goal @ hand.matrix.to_quaternion().inverted(), line)
        twist = (twist + math.pi) % math.tau - math.pi
        rally.set_rotation(self.rig, fore.name, Quaternion(line, .55 * twist) @ fore.matrix.to_quaternion())
        rally.set_rotation(self.rig, hand.name, goal)

    def point(self, key, t, length):
        amount = gate(t, .64, 1.76, length)
        low = key == "PointLow"
        self.body(-.065 * amount if low else -.012 * amount, (22 if low else 6) * amount,
                  chest=9 * amount, shift=(0, -.028 * amount))
        target = point_target(key)
        beat = scalar(t, (.60, 0), (.72, -.023), (.80, .018), (.92, -.015), (1.08, .02), (1.20, 0))
        wrist = (.20, -.39 - beat, 1.17 if key == "PointHigh" else .99 if key == "PointMid" else .79)
        self.left(wrist, target - Vector(wrist), (.88, -.12, -.46), POINT, amount, target=target)
        self.look((16 if key == "PointHigh" else 26 if key == "PointMid" else 42) * amount, 2 * amount)

    def knees(self, t, length):
        depth = scalar(t, (0, 0), (.74, .94), (.92, 1), (1.52, .48), (2.24, 1), (2.55, .92), (length, 0))
        self.body(-.12 * depth, 24 * depth, shift=(.017 * depth, .046 * depth))
        thigh = self.bones["thigh_l"].head.lerp(self.bones["calf_l"].head, .39)
        tap = scalar(t, (0, .045), (.70, .075), (.92, 0), (1.16, .075), (1.52, .085),
                     (2.04, .065), (2.24, 0), (2.48, .064), (length, .07))
        wrist = thigh + Vector((.088 + tap * .35, -.043 - tap, .115 + tap))
        self.left(wrist, (.04, -.23, -.97), (-.55, .72, -.15), RELAXED, gate(t, .68, 2.48, length))
        self.right((-.35, -.23, .95), (-.64, -.20, .74), FRONT, depth)
        self.look(18 * depth)

    def forehand(self, t, length, ready):
        second = 1.12 if ready else 1.96
        first = .68 if ready else .92
        weight = gate(t, .44, 2.64, length)
        hips = scalar(t, (0, 0), (first, -38 if ready else -45), (second, 28 if ready else 25),
                      (1.44 if ready else 2.40, 4), (length, 0))
        hop = .043 * math.sin(math.pi * (t - 1.36) / .32) ** 1.3 if ready and 1.36 < t < 1.68 else 0
        land = scalar(t, (1.52, 0), (1.76, -.034), (2.0, 0)) if ready and t >= 1.52 else 0
        self.body(-.065 * weight + land, 17 * weight, hips, hips * 1.08,
                  shift=(.035 * math.sin(math.radians(hips)), -.023 * weight), hop=hop)
        swing = scalar(t, (0, 0), (first, -1), (second, 1), (1.88 if ready else 2.56, 0), (length, 0))
        centre = position(swing, (-1, (-.55, .025, .95)), (0, (-.23, -.34, 1.05)), (1, (.14, -.44, 1.20)))
        axis = position(swing, (-1, (-.82, .19, .54)), (0, (-.66, -.22, .72)), (1, (.64, -.25, .72)))
        self.right(centre, axis, (0, -1, -.18), weight)
        if ready:
            self.left((.25, -.28, .99 + hop), (.1, -.9, -.42), (.21, -.18, -.95), RELAXED, weight)
        else:
            hip = self.bones["thigh_l"].head
            local = room.rz(hips) @ Vector((.14, -.035, .12))
            self.left(hip + local, room.rz(hips) @ Vector((-.15, -.20, -.96)),
                      room.rz(hips) @ Vector((-.95, -.20, .20)), RELAXED, weight)
        self.look(8 * weight, hips * .15)

    def blade(self, t, length):
        amount = gate(t, .52, 2.60, length)
        tilt = scalar(t, (.52, 0), (1.04, 35), (1.20, 35), (1.52, 0),
                      (2.08, -35), (2.24, -35), (2.60, 0))
        turn = room.rx(-tilt)
        centre = Vector((-.13, -.38, 1.22))
        self.body(-.012 * amount, 5 * amount)
        self.right(centre, turn @ UP, turn @ FRONT, amount)
        face = rally.held_bat(self.rig, self.grip)
        target = face @ (rally.BAT_CENTRE + Vector((.022, -.012, 0)))
        wrist = Vector((.21, -.35, 1.17))
        self.left(wrist, target - wrist, (0, -.95, -.3), POINT, amount, target=target)
        self.look(14 * amount, -6 * amount)

    def toss(self, t, length):
        amount = gate(t, .84, 1.90, length)
        height = scalar(t, (.84, 1.00), (1.24, 1.205), (1.64, 1.205), (2.30, 1.00), (length, 1.00))
        self.body(-.038 * amount, 9 * amount, -9 * amount, -8 * amount)
        palm = Vector((.22, -.386, height))
        direction = Vector((.08, -.997, 0))
        ff, _, pp, _, middle, _ = rally.hand_anatomy(self.rig, "l")
        rotation = basis(direction, UP) @ basis(ff, pp).inverted()
        wrist = palm - rotation @ (middle * .67 + pp * .014)
        self.left(wrist, direction, UP, OPEN, amount)
        self.right((-.41, .02, .99), (-.82, -.1, .56), FRONT, amount)
        self.look((16 - 60 * (height - 1)) * amount, 8 * amount)

    def adjust(self, t, length):
        amount = gate(t, .92, 1.72, length)
        tilt = adjust_turn(t)
        roll = room.rz(tilt)
        self.body(-.044 * amount, 22 * amount, -23 * amount, -46 * amount,
                  shift=(-.073 * amount, -.077 * amount))
        direction = roll @ Vector((-.69, -.72, .03))
        normal = roll @ Vector((.72, -.69, .08))
        ff, _, pp, _, middle, _ = rally.hand_anatomy(self.rig, "l")
        rotation = basis(direction, normal) @ basis(ff, pp).inverted()
        wrist = ADJUST - rotation @ (middle * .67 + pp * .014)
        self.left(wrist, direction, normal, PINCH, amount, pole=(.24, .20, -.96))
        self.look(24 * amount, -22 * amount)

    def approve(self, t, length):
        amount = gate(t, .52, 1.12, length)
        nod = scalar(t, (0, 0), (.56, -4), (.84, 14), (1.12, -2), (length, 0))
        self.body(-.009 * amount, 3 * amount, chest=4 * amount)
        # Turn the hand frame until the thumb-side vector is upright.
        ff, across, pp, *_ = rally.hand_anatomy(self.rig, "l")
        thumb_axis = (ff * .5 + across * .85).normalized()
        q = basis(UP, FRONT) @ basis(thumb_axis, pp).inverted()
        self.left((.255, -.30, 1.15), q @ ff, q @ pp, THUMB, amount, pole=(.75, .1, -.8))
        self.look(nod, 3 * amount)

    def listen(self, t, length):
        amount = gate(t, .76, 3.40, length)
        shift = scalar(t, (0, 0), (.76, .052), (1.60, .050), (2.32, -.042), (3.36, -.037), (length, 0))
        yaw = scalar(t, (0, 0), (.76, 7), (1.76, 5), (2.52, -7), (3.36, -4), (length, 0))
        self.body(-.024 * amount, 4 * amount, yaw, yaw * .65, shift=(shift, .005))
        hip = self.bones["thigh_l"].head
        hand = scalar(t, (0, 0), (.76, 1), (1.60, 1), (2.35, .50), (3.10, .78), (length, 0))
        self.left(hip + Vector((.15, -.046, .15)), (-.35, -.46, -.81), (-.85, .45, .05), RELAXED, hand)
        nod = scalar(t, (0, 0), (.92, -4), (1.24, 13), (1.58, -2), (2.28, -3),
                     (2.72, 12), (3.10, -2), (length, 0))
        self.look(nod, yaw * .30)

    def pose(self, key, f):
        self.reset()
        clip = CLIPS[key]
        if f in (1, clip.frames):
            return
        t = (f - 1) / FPS
        if key in POINT_HEIGHTS:
            self.point(key, t, clip.length)
        elif key in ("ShowWaist", "ShowReady"):
            self.forehand(t, clip.length, key == "ShowReady")
        else:
            pose = {"ShowKnees": self.knees, "ShowBlade": self.blade, "ShowToss": self.toss,
                    "AdjustRacket": self.adjust, "Approve": self.approve, "Listen": self.listen}[key]
            pose(t, clip.length)


def adjust_turn(t):
    return scalar(t, (.92, 0), (1.52, 30), (2.6, 30))


def build():
    before = hashes()
    idle_pose, idle_rest, metadata = import_idle()
    rig, mesh = load_member()
    scene = bpy.context.scene
    scene.render.fps = FPS
    scene.unit_settings.system = "METRIC"
    coach = Coach(rig, idle_pose, idle_rest)
    scene["idle_reference"] = json.dumps(metadata)
    scene["idle_rotations"] = json.dumps({n: list(m.to_quaternion()) for n, m in coach.idle.items()})
    scene["existing_fbx_before"] = json.dumps(before)
    scene["member_game_qa"] = json.dumps(rally.qa_body(mesh))
    for key, clip in CLIPS.items():
        name = clip_name(key)
        print("BAKING", name, flush=True)
        action = rally.make_action(rig, name, clip.frames, clip.loop, lambda f: coach.pose(key, f))
        rally.export(rig, action, clip.frames)
    rally.assign(rig, bpy.data.actions[clip_name("PointHigh")])
    scene.name = "ANIM-006 Coaching Gestures"
    scene.frame_start, scene.frame_end = 1, CLIPS["PointHigh"].frames
    scene.frame_set(1)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(BLEND))
    check()


def angle_row(pose, idle):
    values = {n: rally.angle(m.to_quaternion(), idle[n]) for n, m in pose.items()}
    name = max(values, key=values.get)
    body = max(v for n, v in values.items() if not n.startswith(room.DIGITS))
    return values[name], name, body


def world_pose(rig):
    return {b.name: rig.matrix_world @ b.matrix for b in rig.pose.bones}


def sample_frame(scene, f):
    scene.frame_set(int(f), subframe=f % 1)


def hierarchy(rig):
    return {bone.name: bone.parent.name if bone.parent else None for bone in rig.data.bones}


def import_export(path):
    bpy.ops.wm.read_homefile(use_empty=True)
    scene = bpy.context.scene
    scene.render.fps = FPS
    bpy.ops.import_scene.fbx(filepath=str(path), use_anim=True)
    rig, = (obj for obj in scene.objects if obj.type == "ARMATURE")
    action, = bpy.data.actions
    rally.assign(rig, action)
    first, last = map(round, action.frame_range)
    assert not any(obj.type == "MESH" for obj in scene.objects), path
    data, _ = parse_fbx.parse(str(path))
    objects = next(elem for elem in data.elems if elem.id == b"Objects")
    assert not any(elem.id in {b"Geometry", b"Material", b"Texture", b"Video"} for elem in objects.elems), path
    return scene, rig, action, first, last


def clip_checks(key, clip, poses, idle, grip, palm_local, index_length):
    start, end = poses[0], poses[-1]
    seam = rally.difference(start, end)
    start_diff, start_bone, start_body = angle_row(start, idle)
    end_diff, end_bone, end_body = angle_row(end, idle)
    rec = dict(length_s=clip.length, frames=clip.frames, loop=clip.loop, seam_deg=seam["rotation_deg"],
               seam_m=seam["position_m"], start_vs_idle_max_deg=start_diff, start_vs_idle_bone=start_bone,
               start_vs_idle_body_max_deg=start_body, end_vs_idle_body_max_deg=end_body,
               end_vs_idle_max_deg=end_diff, end_vs_idle_bone=end_bone, key_times_s=clip.keys,
               root_drift_m=rally.foot_diameter([p["Root"].translation for p in poses]))
    feet = {name: [p[name].translation for p in poses] for name in ("foot_l", "foot_r", "ball_l", "ball_r")}
    rec["max_foot_slide_m"] = max(rally.foot_diameter([v.xy for v in group]) for group in feet.values())
    rec["max_foot_lift_m"] = max(max(p.z for p in group) - group[0].z for group in feet.values())
    rec["max_foot_drop_m"] = max(group[0].z - min(p.z for p in group) for group in feet.values())

    def at(t):
        return poses[round(t * FPS * 2)]

    def palm(t):
        return at(t)["hand_l"] @ palm_local

    def ray(pose):
        bone = pose["index_03_l"]
        direction = (bone.to_quaternion() @ Vector((0, 1, 0))).normalized()
        return bone.translation + direction * index_length, direction

    if key in POINT_HEIGHTS:
        t0, t1 = POINT_KEYS["hold_start"], POINT_KEYS["hold_end"]
        target = point_target(key)
        tip, direction = ray(at(t0))
        errors = []
        for pose in poses[round(t0 * FPS * 2):round(t1 * FPS * 2) + 1]:
            origin, vector = ray(pose)
            delta = target - origin
            errors.append((delta - max(0, delta.dot(vector)) * vector).length)
        rec.update(hold_start=t0, hold_end=t1, target_unity_m=rally.unity(target),
                   fingertip_unity_m=rally.unity(tip), fingertip_direction_unity=rally.unity(direction),
                   max_fingertip_ray_miss_m=max(errors))
    elif key == "ShowBlade":
        for label in ("open", "closed"):
            t = clip.keys[f"{label}_s"]
            bat = at(t)["hand_r"] @ grip
            normal = (bat.to_3x3() @ FRONT).normalized()
            rec.update({f"{label}_s": t, f"{label}_blade_normal_unity": rally.unity(normal),
                        f"{label}_tilt_deg": math.degrees(math.asin(normal.z))})
    elif key == "AdjustRacket":
        t0, t1 = clip.keys["grab_s"], clip.keys["release_s"]
        hand = lambda t: at(t)["hand_l"].to_quaternion()
        rec.update(grab_s=t0, release_s=t1, grab_palm_unity_m=rally.unity(palm(t0)),
                   release_palm_unity_m=rally.unity(palm(t1)), target_unity_m=rally.unity(ADJUST),
                   grab_miss_m=(palm(t0) - ADJUST).length,
                   max_hold_palm_miss_m=max((p["hand_l"] @ palm_local - ADJUST).length for p in
                                            poses[round(t0 * FPS * 2):round(t1 * FPS * 2) + 1]),
                   hand_turn_deg=rally.angle(hand(t0), hand(clip.keys["turned_s"])))
    elif key == "ShowToss":
        a, b = palm(clip.keys["palm_start_s"]), palm(clip.keys["release_s"])
        rec.update(release_s=clip.keys["release_s"], palm_start_unity_m=rally.unity(a),
                   palm_top_unity_m=rally.unity(b), palm_start_height_m=a.z, palm_top_height_m=b.z,
                   palm_rise_m=b.z - a.z, palm_horizontal_travel_m=(b.xy - a.xy).length)
    elif key == "ShowKnees":
        rec["pelvis_drop_m"] = start["pelvis"].translation.z - at(clip.keys["first_tap_s"])["pelvis"].translation.z
    elif key == "ShowWaist":
        rec["backswing_pelvis_deg"] = rally.angle(start["pelvis"].to_quaternion(),
                                                at(clip.keys["backswing_s"])["pelvis"].to_quaternion())
    return rec


def check():
    REVIEW.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.open_mainfile(filepath=str(BLEND))
    scene = bpy.context.scene
    rig = bpy.data.objects["Member_A"]
    grip = rally.bat_grip(rig)
    _, _, normal, _, middle, _ = rally.hand_anatomy(rig, "l")
    palm = middle * .67 + normal * .014
    index_length = rig.data.bones["index_03_l"].length
    idle = {n: Quaternion(q) for n, q in json.loads(scene["idle_rotations"]).items()}
    before = json.loads(scene["existing_fbx_before"])
    after = hashes()
    report = dict(clips={}, member_game_qa=json.loads(scene["member_game_qa"]),
                  idle_reference=json.loads(scene["idle_reference"]),
                  idle_comparison="Maximum component rotation against the anatomically retargeted UAL first frame.",
                  plant_measurement="Horizontal drift of both ankle and toe joints, at half-frame intervals.",
                  existing_fbx_count=len(before), existing_fbx_unchanged=after == before,
                  reference_sha256={k: {"before": before[fbx_path(k).name], "after": after[fbx_path(k).name]}
                                    for k in REFERENCES})
    authored = {}
    for key, clip in CLIPS.items():
        rally.assign(rig, bpy.data.actions[clip_name(key)])
        samples = []
        for i in range((clip.frames - 1) * 2 + 1):
            sample_frame(scene, 1 + i / 2)
            samples.append(world_pose(rig))
        authored[key] = samples
    _, reference, _, _, _ = import_export(fbx_path(REFERENCES[0]))
    baseline = hierarchy(reference)
    assert len(baseline) == 53 and report["existing_fbx_unchanged"]
    failures = []
    for key, clip in CLIPS.items():
        name = clip_name(key)
        path = fbx_path(name)
        scene, rig, action, first, last = import_export(path)
        fps = rally.fbx_header_fps(path)
        assert action.name.endswith(name) and last - first == clip.frames - 1 and fps == FPS, name
        assert hierarchy(rig) == baseline, name
        scene.frame_set(first)
        initial = world_pose(rig)
        # Importers may change bone-local axes. Align those axes using the authored
        # first frame and independently compare every sampled world joint position.
        correction = {n: m.to_quaternion().inverted() @ authored[key][0][n].to_quaternion() for n, m in initial.items()}
        poses = []
        error = position_error = 0.
        for i, original in enumerate(authored[key]):
            sample_frame(scene, first + i / 2)
            data = world_pose(rig)
            pose = {}
            for n, m in data.items():
                rotation = m.to_quaternion() @ correction[n]
                recovered = rotation.to_matrix().to_4x4()
                recovered.translation = m.translation
                pose[n] = recovered
                error = max(error, rally.angle(rotation, original[n].to_quaternion()))
                position_error = max(position_error, (m.translation - original[n].translation).length)
            poses.append(pose)
        rec = clip_checks(key, clip, poses, idle, grip, palm, index_length)
        rec.update(bytes=path.stat().st_size, fbx=dict(fps=fps, action=action.name, action_count=1, bones=len(baseline),
                   hierarchy_matches_rally=True, mesh_count=0, material_count=0, texture_count=0,
                   first_frame=first, last_frame=last, max_readback_position_m=position_error,
                   max_readback_rotation_deg=error))
        report["clips"][name] = rec

        limits = {
            "slide": rec["max_foot_slide_m"] < .01,
            "root": rec["root_drift_m"] < .00001,
            "lift": .03 <= rec["max_foot_lift_m"] <= .05 if key == "ShowReady" else rec["max_foot_lift_m"] < .01,
            "drop": rec["max_foot_drop_m"] < .01,
            "seam": not clip.loop or (rec["seam_deg"] < 1 and rec["seam_m"] < .001),
            "FBX round trip": position_error < .001 and error < 1,
        }
        if key in POINT_HEIGHTS:
            limits["ray"] = rec["max_fingertip_ray_miss_m"] <= .08
        elif key == "AdjustRacket":
            limits["grab"] = rec["grab_miss_m"] <= .04 and rec["max_hold_palm_miss_m"] <= .04
        elif key == "ShowToss":
            limits["toss"] = rec["palm_rise_m"] >= .16
        elif key == "ShowBlade":
            limits["tilt"] = abs(rec["open_tilt_deg"] - 35) < 3 and abs(rec["closed_tilt_deg"] + 35) < 3
        rec["failed_limits"] = [label for label, good in limits.items() if not good]
        failures.extend(f"{name}: {label}" for label in rec["failed_limits"])
        print(name, json.dumps(rec), flush=True)
    (REVIEW / "checks.json").write_text(json.dumps(report, indent=2) + "\n")
    if failures:
        raise ValueError(failures)


def review_ball(name, colour, radius=.025):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=radius, segments=16, ring_count=8)
    marker = bpy.context.object
    marker.name = name
    marker.data.materials.append(room.material(name, colour))
    return marker


def stand_in(mesh):
    dep = bpy.context.evaluated_depsgraph_get()
    copy = bpy.data.meshes.new_from_object(mesh.evaluated_get(dep))
    copy.materials.clear()
    copy.materials.append(room.material("Grey player", (.40, .43, .47)))
    proxy = bpy.data.objects.new("Player stand-in", copy)
    bpy.context.collection.objects.link(proxy)
    proxy.rotation_euler.z = math.pi
    return proxy


def captions(key, clip):
    notes = {frame(t): label.removesuffix("_s").replace("_", " ") for label, t in clip.keys.items()}
    if key in POINT_HEIGHTS:
        notes.pop(frame(POINT_KEYS["reach_s"]))
    notes[1] = "idle"
    notes[clip.frames] = "return"
    return dict(sorted(notes.items()))


def render(keys):
    REVIEW.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.open_mainfile(filepath=str(BLEND))
    rig = bpy.data.objects["Member_A"]
    scene = bpy.context.scene
    scene.frame_set(1)
    proxy = stand_in(bpy.data.objects["Member_A_Mesh"])
    bat = rally.bat_mesh()
    grip = rally.bat_grip(rig)
    camera = rally.review_camera(244, 256)
    scene.display.shading.color_type = "MATERIAL"
    member = bpy.data.objects["Member_A_Mesh"]
    member.data = member.data.copy()
    member.data.materials.clear()
    member.data.materials.append(room.material("Coach preview", (.34, .55, .74)))
    # Colour the two faces for Workbench's material mode. The supplied bat uses
    # a single textured material. Polygon normals distinguish its two rubbers.
    bat.data = bat.data.copy()
    bat.data.materials.clear()
    for title, colour in (("Edge and handle", (.57, .41, .24)), ("Red face", (.72, .045, .06)),
                          ("Black face", (.045, .052, .063))):
        bat.data.materials.append(room.material(title, colour))
    for poly in bat.data.polygons:
        if poly.center.z > .065 and abs(poly.normal.y) > .67:
            poly.material_index = 1 if poly.normal.y < 0 else 2
    target = review_ball("Amber target", (1.0, .45, .05), .017)
    ray = room.preview_cylinder("Pointing ray", .005, 1, room.material("Aim ray", (1.0, .56, .10)))
    rally.box("Floor", (0, -.40, -.026), (7, 7, .05), (.22, .26, .29))
    # A full-size table beside the pair for scale.
    rally.box("Table top", (-1.36, -1.82, .737), (1.525, 2.74, .046), (.09, .25, .34))
    rally.box("Table net", (-1.36, -1.82, .829), (1.57, .025, .138), (.10, .15, .20))
    for x in (-1.93, -.79):
        for y in (-2.85, -.80):
            rally.box("Table leg", (x, y, .35), (.045, .045, .70), (.12, .15, .19))
    player_bat = bat.copy()
    player_bat.name = "Review player blade"
    bpy.context.collection.objects.link(player_bat)
    views = {
        "front": ((4.60, -3.4, 1.95), (0, -.37, .86), 2.03),
        "side": ((5.30, -.40, 1.47), (0, -.42, .83), 2.03),
    }

    for key in keys:
        clip = CLIPS[key]
        name = clip_name(key)
        rally.assign(rig, bpy.data.actions[name])
        proxy.location.y = -.65 if key == "AdjustRacket" else -.90
        notes = captions(key, clip)
        markers = []

        def stage(view, f):
            t = (f - 1) / FPS
            bat.matrix_world = rally.held_bat(rig, grip)
            ray.hide_render = True
            player_bat.hide_render = key != "AdjustRacket"
            target.hide_render = key not in POINT_HEIGHTS and key not in ("ShowBlade", "AdjustRacket", "ShowToss")
            if key in POINT_HEIGHTS:
                target.location = point_target(key)
                if clip.keys["hold_start"] <= t <= clip.keys["hold_end"]:
                    tip, direction = index_ray(rig)
                    along = (target.location - tip).dot(direction)
                    endpoint = tip + max(.001, along) * direction
                    ray.location = (tip + endpoint) * .5
                    ray.rotation_euler = direction.to_track_quat("Z", "Y").to_euler()
                    ray.scale.z = (endpoint - tip).length
                    ray.hide_render = False
            elif key == "AdjustRacket":
                target.location = ADJUST
                player_bat.matrix_world = rally.axes(UP, room.rz(adjust_turn(t)) @ FRONT)
                player_bat.location = ADJUST - UP * rally.BAT_CENTRE.z
            elif key == "ShowBlade":
                target.hide_render = not .52 <= t <= 2.6
                target.location = bat.matrix_world @ (rally.BAT_CENTRE + Vector((.022, -.037, 0)))
                normal = bat.matrix_world.to_3x3() @ FRONT
                ray.location = target.location + normal * .045
                ray.rotation_euler = normal.to_track_quat("Z", "Y").to_euler()
                ray.scale.z = .09
                ray.hide_render = target.hide_render
            elif key == "ShowToss":
                target.location = (.22, -.386, 1.205)
                target.hide_render = not .84 <= t <= 1.64
            placement = views[view]
            if key in ("AdjustRacket", "ShowBlade") and view == "side":
                placement = ((-5.3, -.48, 1.55), (0, -.40, .85), 2.03)
            rally.camera_view(camera, *placement)
            rally.update()
            if not target.hide_render:
                projected = world_to_camera_view(scene, camera, target.location)
                col = list(notes).index(f)
                row = list(views).index(view)
                width, height = scene.render.resolution_x, scene.render.resolution_y
                markers.append(((col + projected.x) * width, 32 + row * (height + 24) + (1 - projected.y) * height))

        print("RENDERING", name, flush=True)
        rally.sheet(REVIEW, name, list(notes), list(views), stage, notes)
        if markers:
            # Keep the exact projected target visible when it lies inside the grey body.
            subprocess.run(["python3", "-c", """
from PIL import Image, ImageDraw
import json, sys
path, coords = sys.argv[1:]
image = Image.open(path).convert("RGB")
draw = ImageDraw.Draw(image)
for x, y in json.loads(coords):
    draw.ellipse((x-5, y-5, x+5, y+5), outline="#312010", width=2)
    draw.ellipse((x-4, y-4, x+4, y+4), outline="#ffc363", width=1)
    draw.point((round(x), round(y)), fill="#ffc363")
image.save(path)
""", str(REVIEW / f"{name}_contact_sheet.png"), json.dumps(markers)], check=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--check", action="store_true", help="reimport and verify the existing 11 FBX exports")
    mode.add_argument("--render", nargs="*", choices=tuple(CLIPS), help="render all sheets or only the specified clips")
    args = parser.parse_args(ARGS)
    if args.render is not None:
        render(args.render or CLIPS)
    elif args.check:
        check()
    else:
        build()


if __name__ == "__main__":
    rally.run_and_exit(main)
