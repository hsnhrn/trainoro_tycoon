"""Build the ANIM-008b clips. Use -- --all for the full set."""
import argparse
from dataclasses import dataclass
import hashlib
import json
import math
from pathlib import Path
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import build_offer_racket as offer

import bpy
import bmesh
import numpy as np
from mathutils import Matrix, Quaternion, Vector

coach, rally, room = offer.coach, offer.rally, offer.room
FPS = coach.FPS
READY, LISTEN, SERVE = offer.READY, offer.LISTEN, "TT_Serve"
ART = rally.ART
EQUIPMENT = ART / "Equipment"
REVIEW = coach.OUT / "review/ANIM-008"
PROP_REVIEW = EQUIPMENT / "review/ANIM-008"
CHECKS = REVIEW / "checks.json"
FEET = offer.FEET
UP = coach.UP
FORWARD = coach.FRONT
ALL_EXPORTS = "**/export/**/*"


def local(point):
    x, y, z = point
    return Vector((-x, -z, y))


PICK = local((-.10, .03, .45))
BOUNCE = local((-.15, .76, .55))
BOX = local((-.40, .75, .15))
SHAKE = local((0, 1, .55))
OPPONENT = Matrix.Translation(2 * SHAKE.xy.to_3d()) @ Matrix.Rotation(math.pi, 4, "Z")
REDO = ("Handshake", "TowelWipe")
RADIUS = .020
BOUNCE_RELEASES = (.25, .85)
BOUNCE_HITS = (.40, 1.00)
BOUNCE_CATCHES = (.55, 1.15)
HANDSHAKE = (.60, 1.30)
TOWEL_FACE = (1.00, 1.50)


@dataclass(frozen=True)
class Clip:
    duration: float
    shots: tuple
    start: str = READY
    end: str = READY

    @property
    def frames(self):
        return coach.frame(self.duration)


CLIPS = {
    "FistPump": Clip(1.2, ((0, "Ready"), (.20, "Load"), (.36, "Fist up"),
                           (.56, "Pull"), (.80, "Release"), (1.2, "Ready"))),
    "Frustrated": Clip(1.4, ((0, "Ready"), (.24, "Drop"), (.44, "Thigh tap"),
                             (.64, "Exhale"), (.96, "Recover"), (1.4, "Ready"))),
    "PickUpBall": Clip(2, ((0, "Ready"), (.28, "Left step"), (.64, "Lower"), (.85, "Grab"),
                           (1.04, "Lift"), (1.40, "Rise"), (1.68, "Step back"), (2, "Ready"))),
    "BounceBall": Clip(1.6, ((0, "Ready"), (.25, "Release"), (.40, "Table 1"), (.55, "Catch"),
                            (.85, "Release"), (1, "Table 2"), (1.15, "Catch"), (1.6, "Serve")), end=SERVE),
    "TowelWipe": Clip(3, ((0, "Stand"), (.32, "Turn left"), (.60, "Take towel"), (1.00, "Face"),
                         (1.48, "Wipe face"), (1.84, "Wipe hand"), (2.40, "Replace"), (3, "Stand"))),
    "Handshake": Clip(1.8, ((0, "Listen"), (.32, "Reach"), (.60, "Meet"), (.68, "First shake"),
                           (1.04, "Second shake"), (1.30, "Release"), (1.60, "Lower hands"),
                           (1.8, "Listen")), start=LISTEN, end=LISTEN),
    "WinCelebrate": Clip(2, ((0, "Ready"), (.28, "Lift"), (.56, "Bat up"), (.88, "Crowd"),
                             (1.20, "Release"), (1.52, "Settle"), (2, "Listen")), end=LISTEN),
    "LossStand": Clip(2, ((0, "Ready"), (.36, "Hands on hips"), (.72, "Exhale"), (.96, "Look right"),
                          (1.20, "Look left"), (1.52, "Release"), (2, "Listen")), end=LISTEN),
}


def clip_name(key):
    return "TT_Match_" + key


def swing(t, a, peak, end):
    return coach.scalar(t, (a, 0), (peak, 1), (end, 0))


def offsets(t, *keys):
    return Vector(tuple(coach.scalar(t, *((at, value[i]) for at, value in keys))
                        for i in range(3)))


def smooth_range(t, start, end):
    return rally.smooth((t - start) / (end - start))


class Motion:
    def __init__(self, rig, refs):
        self.rig = rig
        self.refs = refs
        self.rest_feet = {n: rig.data.bones[n].matrix_local.copy() for n in FEET}
        self.bases = {name: offer.local_pose(rig, pose) for name, pose in refs.items()}
        self.grip = rally.bat_grip(rig)
        fingers, across, normal, _, middle, _ = rally.hand_anatomy(rig, "l")
        self.palm = middle * .67 + normal * .014
        self.towel_grab = self.palm.copy()
        self.hand_axes = Matrix((fingers, across, fingers.cross(across))).transposed().to_quaternion()
        self.right_fingers = offer.Offer(rig, refs[READY], refs[LISTEN]).grip_fingers
        offer.apply_pose(rig, refs[LISTEN])
        hand = rig.pose.bones["hand_r"]
        index = rig.pose.bones["index_01_r"]
        axis = hand.matrix.to_quaternion() @ rally.hand_anatomy(rig, "r")[1]
        bend = Quaternion(axis, math.radians(-14.4))
        rally.set_rotation(rig, index.name, bend @ index.matrix.to_quaternion())
        self.listen_index = index.matrix_basis.copy()
        self.fist = {n: (54, 117, 153) for n in room.DIGITS}
        self.fist["thumb"] = (24, 53, 78)
        self.cup = {n: (23, 48, 65) for n in room.DIGITS}
        self.cup["thumb"] = (25, 52, 69)

    def pelvis(self, delta):
        bone = self.rig.pose.bones["pelvis"]
        room.move_bone(self.rig, bone.name, bone.head + Vector(delta), bone.matrix.to_quaternion())

    def turn(self, bone_name, pitch=0, yaw=0, roll=0):
        bone = self.rig.pose.bones[bone_name]
        rotation = room.rz(yaw) @ Matrix.Rotation(math.radians(roll), 3, "Y").to_quaternion() @ room.rx(pitch)
        rally.set_rotation(self.rig, bone_name, rotation @ bone.matrix.to_quaternion())

    def plants(self, plants, steps):
        rig = self.rig
        source = rally.snapshot(rig)
        for side in ("l", "r"):
            ankle, toe = (f"{n}_{side}" for n in ("foot", "ball"))
            chain = (f"thigh_{side}", f"calf_{side}", ankle)
            delta = Vector(steps.get(side, (0, 0, 0)))
            pole = rally.reference_pole(source, *chain)
            offer.aim_limb(rig, source, chain, plants[ankle].translation + delta, pole)
            rally.set_rotation(rig, ankle, plants[ankle].to_quaternion())
            # Toe stays fixed to the shoe. Allow legacy Ready/Listen toe offsets.
            toe_position = rig.pose.bones[ankle].head + plants[toe].translation - plants[ankle].translation
            room.move_bone(rig, toe, toe_position, plants[toe].to_quaternion())

    def hand(self, side, point, weight, fingers, palm, pole, shape=None):
        if weight <= 0:
            return
        rig = self.rig
        wrist = rig.pose.bones[f"hand_{side}"]
        aim = Vector(fingers).normalized()
        normal = Vector(palm) - aim * aim.dot(Vector(palm))
        normal.normalize()
        # Axis 3 follows the anatomical across-finger sign for this hand.
        if side == "l":
            axes = Matrix((aim, normal.cross(aim), normal)).transposed()
            desired = axes.to_quaternion() @ self.hand_axes.inverted()
            local_point = self.palm
        else:
            # Right wrist poses specify the desired bat long axis and red face.
            desired = (rally.axes(aim, normal) @ self.grip.inverted()).to_quaternion()
            local_point = Vector((0, 0, 0))
        start = wrist.matrix.to_quaternion()
        rotation = start.slerp(desired, weight)
        target = (wrist.head + start @ local_point).lerp(Vector(point), weight) - rotation @ local_point
        source = rally.snapshot(rig)
        chain = (f"upperarm_{side}", f"lowerarm_{side}", wrist.name)
        bend = rally.reference_pole(source, *chain).lerp(Vector(pole), weight)
        offer.aim_limb(rig, source, chain, target, bend)
        rally.set_rotation(rig, wrist.name, rotation)
        if shape:
            start_fingers = {n: rig.pose.bones[n].matrix_basis.copy() for n in self.bases[READY]
                             if n.endswith("_l") and n.startswith(tuple(room.DIGITS))}
            coach.bend_fingers(rig, side, shape)
            for n, basis in start_fingers.items():
                bone = rig.pose.bones[n]
                bone.matrix_basis = basis.lerp(bone.matrix_basis, weight)
            rally.update()

    def left(self, point, weight, fingers=(0, -1, 0), palm=(0, 0, -1),
             pole=(1, 0, -.5), shape=None):
        self.hand("l", point, weight, fingers, palm, pole, shape or self.cup)

    def right(self, point, weight, axis=(0, -.20, 1), face=(-1, 0, 0), pole=(-1, .2, -.5)):
        self.hand("r", point, weight, axis, face, pole)

    def transport_right(self, target, weight):
        if not weight:
            return
        rig = self.rig
        source = rally.snapshot(rig)
        chain = ("upperarm_r", "lowerarm_r", "hand_r")
        wrist = source["hand_r"]
        pole = rally.reference_pole(source, *chain)
        offer.aim_limb(rig, source, chain, wrist.translation.lerp(Vector(target), weight),
                       pole.lerp(Vector((-.75, .35, -.15)), weight))
        forearm = rig.pose.bones["lowerarm_r"].matrix.to_quaternion()
        rally.set_rotation(rig, "hand_r", forearm @ source["lowerarm_r"].to_quaternion().inverted()
                           @ wrist.to_quaternion())

    def pose(self, key, frame):
        t = (frame - 1) / FPS
        clip = CLIPS[key]
        rig = self.rig
        relax = smooth_range(t, 1.25, 2) if clip.start != clip.end and clip.end == LISTEN else 0
        props = clip.start == READY and clip.end == LISTEN
        grip = coach.gate(t, .16, clip.duration - .20, clip.duration)
        for bone in rig.pose.bones:
            basis = self.bases[clip.start][bone.name]
            listen_basis = self.bases[LISTEN][bone.name]
            if bone.name == "index_01_r":
                listen_basis = self.listen_index
            if clip.start == LISTEN or key == "TowelWipe":
                basis = listen_basis
            if relax:
                basis = basis.lerp(listen_basis, relax)
            index_stays_on_bat = LISTEN in (clip.start, clip.end) and bone.name.startswith("index_")
            if bone.name in self.right_fingers and grip and not index_stays_on_bat and key != "TowelWipe":
                basis = basis.lerp(self.right_fingers[bone.name], grip)
            bone.matrix_basis = self.bases[clip.start]["Root"] if bone.name == "Root" else basis
        rally.update()

        if props:
            # One compromise stance keeps both shoes planted throughout the transition.
            plants = {n: self.refs[READY][n].lerp(self.refs[LISTEN][n], .50) for n in FEET}
            # A four-degree right heel pivot reconciles the 33-degree reference gap.
            for n in ("foot_r", "ball_r"):
                q = self.refs[READY][n].to_quaternion().slerp(
                    self.refs[LISTEN][n].to_quaternion(), .44 + .12 * relax)
                p = plants[n].translation.copy()
                plants[n] = q.to_matrix().to_4x4()
                plants[n].translation = p
        else:
            plants = {n: self.refs[clip.start][n] for n in FEET}
        getattr(self, key)(t, plants)
        if relax and relax < 1:
            # Lift the index over the rubber as the two reference grips blend.
            hand = rig.pose.bones["hand_r"]
            index = rig.pose.bones["index_01_r"]
            axis = hand.matrix.to_quaternion() @ rally.hand_anatomy(rig, "r")[1]
            lift = 9 * coach.scalar(t, (1.52, 0), (1.68, 1), (1.86, 1), (2, 0))
            rally.set_rotation(rig, index.name,
                               Quaternion(axis, math.radians(-lift)) @ index.matrix.to_quaternion())


    def FistPump(self, t, plants):
        chest = coach.gate(t, .38, .52, 1.14)
        self.pelvis((0, 0, .027 * chest))
        self.turn("spine_01", -7 * chest, -8 * chest)
        self.turn("head", -4 * chest, 9 * chest)
        point = offsets(t, (.14, (.20, -.35, 1.13)), (.36, (.24, -.25, 1.47)),
                        (.53, (.28, -.24, 1.19)), (.72, (.23, -.28, 1.16)))
        self.left(point, coach.gate(t, .30, .65, 1.04), fingers=(.10, -.18, 1),
                  palm=(-1, .2, 0), shape=self.fist)
        self.plants(plants, {})

    def Frustrated(self, t, plants):
        reaction = coach.gate(t, .32, .62, 1.29)
        self.pelvis((.016 * reaction, .016 * reaction, -.029 * reaction))
        self.turn("spine_03", 9 * reaction, -7 * reaction)
        self.turn("head", 25 * reaction, 12 * reaction, -5 * reaction)
        point = offsets(t, (.18, (.27, -.21, 1.03)), (.43, (.192, -.145, .72)),
                        (.61, (.23, -.18, .77)), (.92, (.205, -.25, .96)))
        self.left(point, coach.gate(t, .36, .56, 1.09), fingers=(0, -.08, -1),
                  palm=(-1, .15, 0), shape=coach.OPEN)
        self.plants(plants, {})

    def PickUpBall(self, t, plants):
        down = coach.gate(t, .80, .90, 1.48)
        step = coach.scalar(t, (.08, 0), (.49, 1), (1.46, 1), (1.80, 0))
        lift = .055 * (swing(t, .08, .30, .49) + swing(t, 1.46, 1.64, 1.80))
        self.pelvis((.055 * down, -.19 * down - .045 * step, -.440 * down))
        self.turn("spine_01", 43 * down, 2 * down, -10 * down)
        self.turn("head", 5 * down, 9 * down, 5 * down)
        point = offsets(t, (.24, (.16, -.29, .96)), (.63, (.14, -.41, .24)),
                        (.80, PICK), (.90, PICK), (1.03, (.15, -.41, .16)),
                        (1.34, (.26, -.43, .73)), (1.65, (.20, -.39, 1.04)))
        self.left(point, coach.gate(t, .68, 1.53, 1.95), fingers=(.15, -1, -.15),
                  palm=(0, 0, -1), pole=(.70, .3, -.2))
        self.plants(plants, {"l": (-.035 * step, -.345 * step, lift)})

    def BounceBall(self, t, plants):
        active = coach.gate(t, .24, 1.16, 1.51)
        down = swing(t, .25, .44, .55) + swing(t, .85, 1.04, 1.15)
        self.pelvis((.02 * active, -.04 * active, -.023 * active))
        self.turn("head", 13 * active)
        self.left((BOUNCE.x, BOUNCE.y, 1.017 - .063 * down), active,
                  fingers=(0, -1, -.06), palm=(0, 0, -1))
        self.plants(plants, {})

    def TowelWipe(self, t, plants):
        rig = self.rig
        # The bind pelvis is 0.828 m high. Extend each leg segment slightly
        # so the pelvis can clear 0.85 m with the soles on the floor.
        for side in ("l", "r"):
            for name in ("calf", "foot"):
                bone = rig.pose.bones[f"{name}_{side}"]
                offset = (bone.head - bone.parent.head).normalized() * .016
                room.move_bone(rig, bone.name, bone.head + offset, bone.matrix.to_quaternion())

        reach = (coach.gate(t, .56, .64, .94) + coach.gate(t - 1.8, .56, .64, .94))
        self.pelvis((.016 * reach, .005, .0665))
        self.turn("spine_01", 2 + 5 * reach, 12 * reach, 13 * reach)
        self.turn("head", 6 * reach, 13 * reach)
        self.plants(self.rest_feet, {})

        head = rig.pose.bones["head"].head
        point = offsets(t, (.29, (.31, -.16, .95)), (.56, BOX), (.64, BOX),
                        (.80, (.36, -.23, 1.10)),
                        (1.00, head + Vector((.054, -.126, .114))),
                        (1.21, head + Vector((-.019, -.125, .120))),
                        (1.48, head + Vector((.028, -.130, .094))),
                        (1.84, (.015, -.374, 1.122)), (2.00, (.085, -.372, 1.10)),
                        (2.20, (.36, -.24, .93)), (2.36, BOX), (2.44, BOX),
                        (2.75, (.32, -.18, .90)))
        # Follow the cheek contour as the cloth passes over the nose.
        point.y += coach.scalar(t, (.87, 0), (1.00, .025), (1.08, .019), (1.16, .003),
                                (1.20, 0), (1.28, .002), (1.36, .012), (1.44, .019),
                                (1.50, .023), (1.62, .023), (1.73, 0))
        wipe = coach.gate(t - .67, .30, 1.34, 1.64)
        self.left(point, coach.gate(t, .53, 2.51, 2.94),
                  fingers=(.72 * (1 - wipe), -.68, -.42 + wipe),
                  palm=(-.06, -.8 * wipe, -.96 * (1 - wipe) - .16),
                  pole=(.68, .69, -.46), shape=self.fist)
        beat = coach.gate(t - 1.42, .37, .58, .86)
        wrist = Vector((-.32, -.105, .865)).lerp(Vector((-.055, -.394, 1.035)), beat)
        self.transport_right(wrist, 1)

    def Handshake(self, t, plants):
        reach = coach.gate(t, .58, 1.32, 1.76)
        nod = swing(t, .37, .67, 1.10)
        self.pelvis((0, -.024 * reach, .024 * reach))
        self.turn("spine_01", -2 * reach, -5 * reach)
        self.turn("head", 8 * nod)
        phase = rally.clamp((t - HANDSHAKE[0]) / (HANDSHAKE[1] - HANDSHAKE[0]))
        point = SHAKE + Vector((.0122, 0, .010 * math.sin(4 * math.pi * phase)))
        self.left(point, reach, fingers=(.30, -1, -.40), palm=(-1, 0, .30),
                  pole=(.65, .35, -.65), shape=coach.RELAXED)
        self.right((-.31, .035, .80), reach, axis=(-.21, .71, -.78),
                   face=(-1, -.26, 0))
        self.plants(plants, {})

    def WinCelebrate(self, t, plants):
        pride = coach.gate(t, .52, 1.0, 1.65)
        crowd = swing(t, .46, .96, 1.64)
        self.pelvis((-.023 * crowd, .010 * pride, .038 * pride))
        self.turn("spine_01", -9 * pride, 22 * crowd, -4 * pride)
        self.turn("head", -9 * pride, 23 * crowd)
        self.left((.42 + .08 * crowd, -.17, 1.52), pride, fingers=(.21, -.05, 1),
                  palm=(-1, 0, 0), pole=(.8, .68, -.3), shape=self.fist)
        self.right((-.48, -.13 - .13 * crowd, 1.49), pride, axis=offsets(t, (0, (-.48, -.82, .33)), (.35, (-.48, -.82, .33)),
                               (.53, (-.55, -.25, .79))))
        self.plants(plants, {})

    def LossStand(self, t, plants):
        reaction = coach.gate(t, .36, 1.36, 1.86)
        breath = coach.scalar(t, (0, 0), (.42, 1), (1.19, -.44), (1.55, 0))
        shake = coach.scalar(t, (0, 0), (.68, 0), (.88, -12), (1.13, 12), (1.34, 0))
        self.pelvis((.015 * reaction, .008 * reaction, .011 * breath))
        self.turn("spine_01", 7 * reaction - 4 * breath)
        self.turn("head", 12 * reaction, shake)
        self.left((.207, -.045, .86), reaction, fingers=(0, -.18, -1),
                  palm=(-1, 0, 0), pole=(1, .43, -.2), shape=coach.RELAXED)
        self.transport_right((-.28, -.02, .87), reaction)
        self.plants(plants, {})


def material(name, colour, roughness, metallic=0):
    mat = room.material(name, colour)
    mat.diffuse_color = (*colour, 1)
    mat.use_nodes = True
    shader = mat.node_tree.nodes.get("Principled BSDF")
    shader.inputs["Base Color"].default_value = (*colour, 1)
    shader.inputs["Roughness"].default_value = roughness
    shader.inputs["Metallic"].default_value = metallic
    return mat


def create_prop(name, vertices, faces, mat, smooth):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(vertices, [], faces)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bmesh.ops.triangulate(bm, faces=list(bm.faces))
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(mat)
    for face in mesh.polygons:
        face.use_smooth = smooth
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    # Pack an atlas without overlapping the cloth sides or the tray interior.
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(65), island_margin=.023)
    bpy.ops.object.mode_set(mode="OBJECT")
    return obj


def loft(name, rings, mat, smooth=False):
    count = len(rings[0])
    faces = [tuple(reversed(range(count)))]
    for j in range(len(rings) - 1):
        for i in range(count):
            a, b = j * count, (j + 1) * count
            k = (i + 1) % count
            faces.append((a+i, a+k, b+k, b+i))
    faces.append(tuple(range((len(rings)-1)*count, len(rings)*count)))
    return create_prop(name, [v for ring in rings for v in ring], faces, mat, smooth)


def rectangle(w, d, bevel, z):
    x, y = w / 2, d / 2
    return ((x-bevel, -y, z), (x, -y+bevel, z), (x, y-bevel, z), (x-bevel, y, z),
            (-x+bevel, y, z), (-x, y-bevel, z), (-x, -y+bevel, z), (-x+bevel, -y, z))


def towel_models():
    cotton = material("Warm white cotton", (.77, .77, .72), .94)
    folded = loft("Towel_Folded", [
        [(x, y + .068, z + ripple * math.cos(40*x) - .030) for x, y, _ in rectangle(w, d, .023, z)]
        for w, d, z, ripple in (
            (.269, .168, 0, 0), (.293, .195, .005, .0007),
            (.300, .201, .010, .0010), (.294, .191, .014, .0010),
            (.298, .198, .019, .0011), (.289, .191, .026, .0014),
            (.254, .162, .030, .0017),
        )
    ], cotton, True)

    nx, nz = 7, 8
    layer = nx * nz
    verts, faces = [], []
    for side in (-1, 1):
        for j in range(nz):
            v = j / (nz - 1)
            for i in range(nx):
                u = 2 * i / (nx - 1) - 1
                width = .035 + .115 * rally.smooth(v / .73)
                x = u * width + .018 * math.sin(v * 2.8)
                y = .018 * math.sin(8.7 * u + 2.1 * v) * (.42 + .58 * v)
                y += .012 * math.sin(5.2 * v) + side * .0019
                z = -.445 * v - .019 * u * u * (1 - v) + .008 * v * math.cos(6 * u)
                verts.append((x, y, z))
    for k in (0, layer):
        for j in range(nz - 1):
            for i in range(nx - 1):
                a = k + j * nx + i
                faces.append((a, a+1, a+1+nx, a+nx))
    rim = (list(range(nx))
           + [j * nx + nx - 1 for j in range(1, nz)]
           + [(nz - 1) * nx + i for i in range(nx - 2, -1, -1)]
           + [j * nx for j in range(nz - 2, 0, -1)])
    for a, b in zip(rim, rim[1:] + rim[:1]):
        faces.append((a, a+layer, b+layer, b))
    return [folded, create_prop("Towel_Held", verts, faces, cotton, True)]


def box_model():
    steel = material("Slate powder coating", (.053, .112, .134), .40, .25)
    return [loft("TowelBox", [rectangle(*row) for row in (
        (.335, .250, .039, 0), (.355, .266, .047, .011),
        (.355, .266, .047, .030), (.320, .235, .041, .047),
        (.121, .100, .020, .054), (.101, .082, .017, .077),
        (.101, .082, .017, .495), (.133, .107, .021, .533),
        (.295, .220, .035, .550), (.322, .240, .035, .581),
        (.382, .286, .031, .725), (.400, .300, .028, .742),
        (.400, .300, .028, .750), (.373, .273, .022, .750),
        (.367, .267, .022, .739), (.310, .224, .024, .715),
        (.280, .197, .024, .713),
    )], steel)]


def build_props():
    for name, make in (("Towel", towel_models), ("TowelBox", box_model)):
        bpy.ops.wm.read_homefile(use_empty=True)
        objects = make()
        for obj in objects:
            obj.select_set(True)
        bpy.context.view_layer.objects.active = objects[0]
        bpy.context.preferences.filepaths.save_version = 0
        bpy.ops.wm.save_as_mainfile(filepath=str(EQUIPMENT / f"{name}.blend"))
        bpy.ops.export_scene.fbx(filepath=str(EQUIPMENT / "export" / f"{name}.fbx"),
                                 use_selection=True, object_types={"MESH"},
                                 apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z",
                                 axis_up="Y", mesh_smooth_type="FACE", bake_anim=False)


def output_paths(keys):
    clips = {coach.fbx_path(clip_name(key)) for key in keys}
    if keys == REDO:
        return clips
    return clips | {
        EQUIPMENT / "export" / f"{name}.fbx" for name in ("Towel", "TowelBox")
    }


def export_hashes(keys):
    outputs = output_paths(keys)
    return {p.relative_to(ART).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest()
            for p in sorted(ART.glob(ALL_EXPORTS)) if p.is_file() and p not in outputs}


def references():
    anchors = offer.author_first("RallyAnims.blend", (READY, SERVE))
    anchors.update(offer.author_first("CoachAnims.blend", (LISTEN,)))
    return {name: offer.import_motion(name, pose, 1)[0][0] for name, pose in anchors.items()}


def build_clips(refs, keys):
    rig, _ = coach.load_member()
    bpy.context.scene.render.fps = FPS
    motion = Motion(rig, refs)
    for key in keys:
        clip = CLIPS[key]

        def pose(frame):
            motion.pose(key, frame)

        action = rally.make_action(rig, clip_name(key), clip.frames, False, pose)
        rally.export(rig, action, clip.frames)
        print(f"Built {clip_name(key)}", flush=True)


def read_clips(refs, keys):
    rig, _ = coach.load_member()
    motion = Motion(rig, refs)
    opening = {}
    for key in keys:
        motion.pose(key, 1)
        opening[key] = coach.world_pose(rig)

    poses, metadata = {}, {}
    for key in keys:
        samples = (CLIPS[key].frames - 1) * offer.SUBSTEPS + 1
        poses[key], metadata[key] = offer.import_motion(clip_name(key), opening[key], samples)
    return poses, metadata


def sample_index(time):
    return round(time * FPS * offer.SUBSTEPS)


def ball_position(key, t, get_palm):
    if key == "PickUpBall":
        return Vector((PICK.x, PICK.y, RADIUS)) if t < .85 else get_palm(t)
    for release, bounce, catch in zip(BOUNCE_RELEASES, BOUNCE_HITS, BOUNCE_CATCHES):
        impact = BOUNCE + UP * RADIUS
        gravity = 9.81
        if release <= t <= bounce:
            u, end = (t - release), bounce - release
            return get_palm(release).lerp(impact, u / end) + UP * (.5 * gravity * u * (end - u))
        if bounce < t < catch:
            u, end = (t - bounce), catch - bounce
            return impact.lerp(get_palm(catch), u / end) + UP * (.5 * gravity * u * (end - u))
    return get_palm(t)


def contact_rows(key, frames, palm):
    def palm_at(t):
        return frames[sample_index(t)]["hand_l"] @ palm

    def row(label, t, point, target):
        return {"event": label, "time_s": t, "frame_25fps_from_1": round(1 + t * FPS, 4),
                "position_m": rally.unity(point), "target_m": rally.unity(target),
                "error_m": (point - target).length}

    if key == "PickUpBall":
        return [row("grab from floor", .85, palm_at(.85), PICK)]
    if key == "BounceBall":
        result = []
        for i, (release, bounce, catch) in enumerate(zip(BOUNCE_RELEASES, BOUNCE_HITS, BOUNCE_CATCHES), 1):
            for event, time, target in (("release", release, palm_at(release)),
                                         ("table surface", bounce, BOUNCE),
                                         ("catch", catch, palm_at(catch))):
                ball = ball_position(key, time, palm_at)
                if event == "table surface":
                    ball -= UP * RADIUS
                result.append(row(f"{event} {i}", time, ball, target))
        return result
    if key == "TowelWipe":
        return [row(event, t, palm_at(t), BOX) for event, t in (("take", .6), ("replace", 2.4))]
    if key == "Handshake":
        first, last = map(sample_index, HANDSHAKE)
        times = [i / (FPS * offer.SUBSTEPS) for i in range(first, last+1)]
        return [row("handshake hold", t, palm_at(t), SHAKE) for t in times]
    return []


def foot_slide(key, poses):
    # Planted intervals are contiguous. Compare points within each plant, since
    # a named step changes where that shoe is planted.
    total = CLIPS[key].duration
    windows = {s: ((0, total),) for s in ("l", "r")}
    if key == "PickUpBall":
        windows["l"] = ((0, .08), (.49, 1.46), (1.80, total))
    return max(rally.foot_diameter([p[bone].translation for p in poses[sample_index(a):sample_index(b)+1]])
               for side, spans in windows.items() for a, b in spans
               for bone in (f"foot_{side}", f"ball_{side}"))


def bat_clearance(rig, mesh, bat, grip, poses):
    # Keep blade vs all body surfaces. The handle can touch the gripping skin,
    # which is masked out for handle vs body only.
    bv, bt = offer.mesh_surface(bat)
    blade = bt[np.any(bv[bt, 2] > .063, axis=1)]
    handle = bt[np.all(bv[bt, 2] <= .063, axis=1)]
    right_hand = {g.index for g in mesh.vertex_groups if g.name == "hand_r"
                  or (g.name.endswith("_r") and g.name.startswith(tuple(room.DIGITS)))}
    grip_skin = {v.index for v in mesh.data.vertices if
                 sum(g.weight for g in v.groups if g.group in right_hand) > .25}
    best, worst_time, hits = .6, 0, []
    for i, pose in enumerate(poses):
        offer.apply_pose(rig, pose)
        body, triangles = offer.mesh_surface(mesh)
        bat_matrix = np.asarray(pose["hand_r"] @ grip)
        vertices = bv @ bat_matrix[:3, :3].T + bat_matrix[:3, 3]
        other_skin = triangles[~np.isin(triangles, list(grip_skin)).any(axis=1)]
        time = i / (FPS * offer.SUBSTEPS)
        count = 0
        for skin, prop in ((triangles, blade), (other_skin, handle)):
            # Discard vertices outside the other object's expanded bounds.
            # The overlap check still runs when an earlier pose has intersected.
            pad = max(best, .001)
            nearby = body[skin]
            low, high = vertices.min(axis=0) - pad, vertices.max(axis=0) + pad
            mask = ((nearby.max(axis=1) >= low) & (nearby.min(axis=1) <= high)).all(axis=1)
            if np.any(mask):
                subset = skin[mask]
                used, reindex = np.unique(subset, return_inverse=True)
                prop_used, prop_index = np.unique(prop, return_inverse=True)
                distance, intersections = offer.surface_gap(
                    (body[used], reindex.reshape(-1, 3)),
                    (vertices[prop_used], prop_index.reshape(-1, 3)), best)
                count += intersections
                if distance < best:
                    best, worst_time = distance, time
        if count:
            hits.append(time)
    return {"minimum_m": best, "time_s": worst_time, "intersection_times_s": hits,
            "sample_interval_s": 1 / (FPS * offer.SUBSTEPS),
            "grip_skin": "Right hand and fingers excluded only for handle contact"}


def handshake_clearance(rig, mesh, bat, grip, poses):
    hand_groups = {g.index for g in mesh.vertex_groups if g.name in ("hand_l", "hand_r")
                   or g.name.startswith(tuple(room.DIGITS))}
    hand_skin = [v.index for v in mesh.data.vertices if
                 sum(g.weight for g in v.groups if g.group in hand_groups) > .25]
    bat_vertices, bat_triangles = offer.mesh_surface(bat)
    opposite = np.asarray(OPPONENT)
    minimum_body = rig.dimensions.length
    hand_gaps = []
    minimum_time = None
    violations = []
    order = sorted(range(len(poses)), key=lambda i: abs(i - sample_index(.95)))
    for i in order:
        pose = poses[i]
        offer.apply_pose(rig, pose)
        vertices, triangles = offer.mesh_surface(mesh)
        mirrored = vertices @ opposite[:3, :3].T + opposite[:3, 3]
        mask = np.isin(triangles, hand_skin).any(axis=1)
        body_ids, body_idx = np.unique(triangles[~mask], return_inverse=True)
        body = body_idx.reshape(-1, 3)
        body_gap = offer.surface_gap((vertices[body_ids], body), (mirrored[body_ids], body),
                                       minimum_body)[0]
        time = i / (FPS * offer.SUBSTEPS)
        if body_gap < minimum_body:
            minimum_body, minimum_time = body_gap, time
        a, b = [offer.tree_for((points, triangles)) for points in (vertices, mirrored)]
        bat_matrix = np.asarray(pose["hand_r"] @ grip)
        racket = bat_vertices @ bat_matrix[:3, :3].T + bat_matrix[:3, 3]
        mirror_racket = racket @ opposite[:3, :3].T + opposite[:3, 3]
        prop_a, prop_b = [offer.tree_for((points, bat_triangles)) for points in (racket, mirror_racket)]
        if a.overlap(b) or prop_a.overlap(b) or prop_b.overlap(a) or prop_a.overlap(prop_b):
            violations.append(time)
        if HANDSHAKE[0] <= time <= HANDSHAKE[1]:
            hand_ids, hand_idx = np.unique(triangles[mask], return_inverse=True)
            hands = hand_idx.reshape(-1, 3)
            hand_gaps.append(offer.surface_gap(
                (vertices[hand_ids], hands), (mirrored[hand_ids], hands), .05)[0])
    return {"minimum_body_gap_m_excluding_hands": minimum_body, "time_s": minimum_time,
            "minimum_hand_gap_during_hold_m": min(hand_gaps),
            "maximum_hand_gap_during_hold_m": max(hand_gaps),
            "intersection_times_s": sorted(violations),
            "root_spacing_m": OPPONENT.translation.length,
            "sample_interval_s": 1 / (FPS * offer.SUBSTEPS)}


def towel_posture(poses):
    def bend(pose, side):
        hip, knee, ankle = (pose[f"{name}_{side}"].translation
                            for name in ("thigh", "calf", "foot"))
        return math.degrees((knee - hip).angle(ankle - knee))

    return {"lowest_hip_height_m": min(p["pelvis"].translation.z for p in poses),
            "largest_knee_bend_deg": max(bend(p, s) for p in poses for s in ("l", "r"))}


def held_towel_pose(hand, palm):
    across = hand.to_quaternion() @ Vector((0, 0, 1))
    transform = Matrix.Rotation(math.atan2(across.y, across.x), 4, "Z")
    transform.translation = hand @ palm
    return transform


def towel_face_clearance(rig, mesh, poses, palm):
    towel = append_prop("Towel", "Towel_Held")
    cloth, cloth_faces = offer.mesh_surface(towel)
    head_group = mesh.vertex_groups["head"].index
    head_skin = [v.index for v in mesh.data.vertices if
                 any(g.group == head_group and g.weight > .7 for g in v.groups)]
    gaps = []
    first, last = map(sample_index, TOWEL_FACE)
    for p in poses[first:last + 1]:
        offer.apply_pose(rig, p)
        vertices, triangles = offer.mesh_surface(mesh)
        # Keep the front of the head, omitting hair and the back of the skull.
        head = p["head"].translation
        front = [v for v in head_skin if vertices[v, 1] < head.y - .04]
        face_ids, face_idx = np.unique(triangles[np.isin(triangles, front).all(axis=1)],
                                      return_inverse=True)
        transform = np.asarray(held_towel_pose(p["hand_l"], palm))
        draped = cloth @ transform[:3, :3].T + transform[:3, 3]
        gap, _ = offer.surface_gap((vertices[face_ids], face_idx.reshape(-1, 3)), (draped, cloth_faces), .10)
        gaps.append(gap)
    return {"interval_s": list(TOWEL_FACE), "min_gap_m": min(gaps), "max_gap_m": max(gaps)}


def attach_times(times):
    return [{"time_s": t, "frame_25fps_from_1": round(1 + t * FPS, 4)} for t in times]


def verify(refs, poses, info, before, previous):
    _, drive, _, _, _ = coach.import_export(coach.fbx_path(offer.DRIVE))
    hierarchy = coach.hierarchy(drive)
    rig, mesh = coach.load_member()
    motion = Motion(rig, refs)
    bat = rally.bat_mesh()
    keys = tuple(poses)
    report = {} if keys != REDO else previous.get("clips", {}).copy()
    failures = [item for item in previous.get("failed_limits", [])
                if item.split(":")[0] in report and item.split(":")[0] not in keys]
    for key in keys:
        clip = CLIPS[key]
        samples, data = poses[key], info[key]
        matching = data.pop("hierarchy") == hierarchy
        contacts = contact_rows(key, samples, motion.palm)
        errors = [contact["error_m"] for contact in contacts]
        end_error = rally.difference(samples[-1], refs[clip.end])["rotation_deg"]
        start_error = rally.difference(samples[0], refs[clip.start])["rotation_deg"]
        slide = foot_slide(key, samples)
        root = rally.foot_diameter([p["Root"].translation for p in samples])
        ret = max((samples[-1][n].translation - samples[0][n].translation).length for n in FEET)
        clearance = bat_clearance(rig, mesh, bat, motion.grip, samples)
        if key == "Handshake":
            peak_pair_separation = max(
                (local(row["position_m"]) - OPPONENT @ local(row["position_m"])).length for row in contacts)
            errors.append(peak_pair_separation / 2)
        else:
            peak_pair_separation = None
        report[key] = dict(length_s=(data["frames"] - 1) / data["fps"], frames=data["frames"],
                           loop=False, max_foot_slide_m=slide, root_drift_m=root,
                           start_reference=clip.start, end_reference=clip.end,
                           start_max_deg=start_error, end_max_deg=end_error, feet_return_m=ret,
                           exact_points=contacts, max_exact_point_error_m=max(errors, default=0),
                           handshake_max_palm_separation_m=peak_pair_separation,
                           bat_body_clearance=clearance,
                           fbx=dict(data, hierarchy_matches_rally=matching,
                                    bytes=coach.fbx_path(clip_name(key)).stat().st_size))
        limits = {
            "FBX": matching and data["frames"] == clip.frames and data["fps"] == FPS
            and data["bones"] == len(hierarchy) and data["action_count"] == 1
            and data["action"].endswith(clip_name(key)),
            "foot slide": slide < .01,
            "root drift": root < .00010,
            "reference rotations": max(start_error, end_error) < 15,
            "contact": max(errors, default=0) <= .02,
            "feet return": ret <= {"PickUpBall": .02, "TowelWipe": .03}.get(key, math.inf),
            "bat clearance": not clearance["intersection_times_s"],
        }
        if key == "Handshake":
            pair = handshake_clearance(rig, mesh, bat, motion.grip, samples)
            report[key]["handshake_pair_clearance"] = pair
            limits.update({
                "gap between bodies": pair["minimum_body_gap_m_excluding_hands"] >= .05,
                "hand contact": pair["maximum_hand_gap_during_hold_m"] <= .002,
                "pair intersections": not pair["intersection_times_s"],
            })
            print("PAIR", pair, flush=True)
        if key == "TowelWipe":
            posture = towel_posture(samples)
            report[key].update(posture)
            face = towel_face_clearance(rig, mesh, samples, motion.towel_grab)
            report[key]["towel_face_clearance"] = face
            # Ready Idle is a crouch. Its reference angles remain in the report
            # for runtime blending, while the redo limits require standing.
            report[key]["reference_rotation_limit_applied"] = False
            del limits["reference rotations"]
            limits.update({"hip height": posture["lowest_hip_height_m"] > .85,
                           "knee bend": posture["largest_knee_bend_deg"] < 25})
            print("POSTURE", posture, "FACE", face, flush=True)
        failures.extend(f"{key}: {name}" for name, passes in limits.items() if not passes)
        print(key, f"slide {slide:.4f} start {start_error:.2f} end {end_error:.2f} "
              f"contact {max(errors, default=0):.4f} bat {clearance['minimum_m']:.4f} "
              f"hit frames {clearance['intersection_times_s'][::10]}", flush=True)

    after = export_hashes(keys)
    if before != after:
        failures.append("existing export hashes changed")
    result = dict(clips=report,
                  attachments_dict=dict(
                      coordinate_space="Member_A hand_l bone-local Blender axes in metres",
                      ball_offset_from_LeftHand_m=list(motion.palm),
                      towel_offset_from_LeftHand_m=list(motion.towel_grab),
                      pickup_attach=attach_times((.85,)), pickup_release=[],
                      bounce_attach=attach_times((0, *BOUNCE_CATCHES)),
                      bounce_release=attach_times(BOUNCE_RELEASES),
                      towel_attach=attach_times((.6,)), towel_release=attach_times((2.4,))),
                  existing_export_count=len(before), existing_exports_unchanged=after == before,
                  export_sha256_before=before, export_sha256_after=after, failed_limits=failures)
    CHECKS.write_text(json.dumps(result, indent=2) + "\n")
    print("FAILED_LIMITS", failures, flush=True)
    return failures


def append_prop(blend, name):
    with bpy.data.libraries.load(str(EQUIPMENT / f"{blend}.blend"), link=False) as (src, dst):
        dst.objects = [name]
    obj = dst.objects[0]
    bpy.context.collection.objects.link(obj)
    return obj


def review_table():
    rally.box("Blue table top", (0, -.76, .745), (1.525, .82, .030), (.045, .18, .32))
    for x in (-.754, .754):
        rally.box("White sideline", (x, -.76, .7607), (.017, .82, .0014), (.83, .86, .86))
    rally.box("White end line", (0, -.36, .7607), (1.525, .019, .0014), (.83, .86, .86))
    for x in (-.61, .61):
        rally.box("Table leg", (x, -.82, .365), (.063, .063, .73), (.10, .12, .15))


def flat_body(mesh, name, colour):
    mesh.data = mesh.data.copy()
    mesh.data.materials.clear()
    mesh.data.materials.append(material(name, colour, .7))


def show_bat():
    bat = rally.bat_mesh()
    bat.data.materials.clear()
    for title, colour in (("Edge and handle", (.57, .41, .24)), ("Red face", (.72, .045, .06)),
                          ("Black face", (.045, .052, .063))):
        bat.data.materials.append(material(title, colour, .7))
    for poly in bat.data.polygons:
        if poly.center.z > .065 and abs(poly.normal.y) > .67:
            poly.material_index = 1 if poly.normal.y < 0 else 2
    return bat


def render_clip(key, frames):
    clip = CLIPS[key]
    rig, mesh = coach.load_member()
    grip = rally.bat_grip(rig)
    _, _, normal, _, middle, _ = rally.hand_anatomy(rig, "l")
    palm = middle * .67 + normal * .014
    second, second_bat, ball, folded, held = (None,) * 5
    flat_body(mesh, "Player teal", (.12, .48, .50))
    bat = show_bat()
    rally.box("Floor", (0, -1.38, -.033), (200, 200, .066), (.22, .25, .29))
    views = {"front": ((2.3, -4.8, 2.18), (0, -.18, .80), 1.94),
             "side": ((-4.9, -.88, 1.86), (0, -.18, .80), 1.94)}

    if key == "Handshake":
        second, other_mesh = offer.duplicate_player(rig, mesh)
        placement = OPPONENT
        second.matrix_world = placement
        flat_body(other_mesh, "Opponent slate blue", (.27, .38, .68))
        second_bat = bat.copy()
        bpy.context.collection.objects.link(second_bat)
        views = {"front": ((2.8, -3.4, 1.94), (0, -.55, .80), 2.43),
                 "side": ((-5.7, -.55, 1.94), (0, -.55, .82), 2.31)}
    if key in ("PickUpBall", "BounceBall"):
        ball = coach.review_ball("40 mm ball", (1.0, .67, .20), RADIUS)
        if key == "BounceBall":
            review_table()
            views = {"front": ((2.0, -4.6, 2.34), (0, -.36, .86), 2.19),
                     "side": ((-5.0, -.28, 1.89), (0, -.32, .86), 2.20)}
        else:
            views = {"front": ((1.85, -4.4, 1.89), (0, -.27, .76), 1.90),
                     "side": ((5.0, -.86, 1.57), (0, -.30, .76), 1.90)}
    if key == "TowelWipe":
        box = append_prop("TowelBox", "TowelBox")
        box.location = BOX - UP * .75
        folded = append_prop("Towel", "Towel_Folded")
        held = append_prop("Towel", "Towel_Held")
        folded.location = BOX
        views = {"front": ((2.0, -4.9, 2.19), (.16, -.15, .82), 1.97),
                 "side": ((4.8, -1.15, 2.11), (.16, -.18, .82), 1.97)}

    camera = rally.review_camera(490 if second else 400, 367)
    bpy.context.scene.display.shading.color_type = "MATERIAL"
    times = {coach.frame(t): t for t, _ in clip.shots}
    notes = {coach.frame(t): f"{title}" if t == (coach.frame(t)-1)/FPS else f"{title} ({t:.2f}s)"
             for t, title in clip.shots}
    def stage(view, frame):
        t = times[frame]
        pose = frames[sample_index(t)]
        offer.apply_pose(rig, pose)
        bat.matrix_world = pose["hand_r"] @ grip
        if second:
            offer.apply_pose(second, pose)
            second_bat.matrix_world = placement @ pose["hand_r"] @ grip
        if ball:
            ball.location = ball_position(key, t, lambda time: frames[sample_index(time)]["hand_l"] @ palm)
        if held:
            carried = .60 <= t < 2.40
            unfolded = .83 <= t <= 2.19
            held.hide_render = not unfolded
            folded.hide_render = unfolded
            # Keep the hanging cloth vertical as the wrist turns.
            held.matrix_world = held_towel_pose(pose["hand_l"], palm)
            folded.location = held.location if carried else BOX
        if key == "PickUpBall" and .60 <= t <= 1.08:
            position = (2.4, -4.4, 1.45) if view == "front" else (5.0, -1.72, 1.35)
            rally.camera_view(camera, position, (.025, -.37, .42), 1.30)
        else:
            rally.camera_view(camera, *views[view])
        rally.update()

    rally.sheet(REVIEW, clip_name(key), list(times), list(views), stage, notes)


def qa_props():
    sys.path.insert(0, str(rally.QA))
    import qa_check
    import review_shots

    PROP_REVIEW.mkdir(exist_ok=True, parents=True)
    stats = {}
    for prop, names, budget in (("Towel", ("Towel_Folded", "Towel_Held"), 300),
                                ("TowelBox", ("TowelBox",), 600)):
        bpy.ops.wm.open_mainfile(filepath=str(EQUIPMENT / f"{prop}.blend"))
        bpy.context.scene.display.shading.color_type = "MATERIAL"
        for name in names:
            obj = bpy.data.objects[name]
            report = qa_check.run(objects=[name], profile="game", max_tris=budget)
            report["dimensions_m"] = list(obj.dimensions)
            report["materials"] = len(obj.data.materials)
            stats[name] = report
            review_shots.run(objects=[name], out=str(PROP_REVIEW / f"{name}.png"),
                             views=["front", "right", "three_quarter"], mode="material", res=420)
        stats[names[0]]["fbx_bytes"] = (EQUIPMENT / "export" / f"{prop}.fbx").stat().st_size
    (PROP_REVIEW / "qa.json").write_text(json.dumps(stats, indent=2) + "\n")
    if any(not entry["pass"] for entry in stats.values()):
        raise ValueError(f"Prop QA failed. See {PROP_REVIEW / 'qa.json'}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--check", action="store_true")
    mode.add_argument("--render", action="store_true")
    parser.add_argument("--all", action="store_true", help="Build, check or render the full ANIM-008 set")
    args = parser.parse_args(coach.ARGS)
    keys = tuple(CLIPS) if args.all else REDO
    REVIEW.mkdir(exist_ok=True, parents=True)
    previous = json.loads(CHECKS.read_text()) if CHECKS.exists() else {}
    before = export_hashes(keys)
    if args.check and set(previous.get("export_sha256_before", ())) == set(before):
        before = previous["export_sha256_before"]
    refs = references()
    if not (args.check or args.render):
        if args.all:
            build_props()
        build_clips(refs, keys)
    poses, metadata = read_clips(refs, keys)
    if args.render:
        for key, frames in poses.items():
            render_clip(key, frames)
        if args.all:
            qa_props()
    elif verify(refs, poses, metadata, before, previous):
        raise ValueError("See failed_limits in checks.json")


if __name__ == "__main__":
    rally.run_and_exit(main)
