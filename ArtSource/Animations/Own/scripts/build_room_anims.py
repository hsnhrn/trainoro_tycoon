"""ANIM-003 room activity FK bakes. Run headless, then run again with -- --render."""
from dataclasses import dataclass
import argparse
import hashlib
import json
import math
from pathlib import Path
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector, Quaternion
from mathutils.bvhtree import BVHTree

sys.dont_write_bytecode = True
sys.path.insert(0,str(Path(__file__).resolve().parent))
from build_rally_anims import (
    ART, OUT, FPS, REFERENCE, SOURCE, assign, axes, camera_view, clamp, difference,
    export, fbx_header_fps, foot_diameter, hand_anatomy, make_action, qa_body,
    review_camera, run_and_exit, set_rotation, sheet, smooth, snapshot, spline, unity, update,
)
from build_changing_anims import load_member, reference

REVIEW = OUT / "review/ANIM-003"
BLEND = OUT / "RoomAnims.blend"
USE = OUT / "export/room_anims.json"
STAND_SEATS = ART/"TournamentHall/review/seats.json"
UAL = ART/"Animations/UAL1/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx"
FRONT_SEAT = next(s for s in json.loads(STAND_SEATS.read_text())["seats"] if s["row"] == 1 and s["column"] == 3)
BIKE, RUN, CLAP, CHEER, CAFE, DESK, ROW, DUMB, PRESS, LIE = (
    "TT_Gym_Bike","TT_Gym_Treadmill","TT_Spectator_Clap","TT_Spectator_Cheer","TT_Cafe_Drink",
    "TT_Desk_Type","TT_Gym_Row","TT_Gym_Dumbbell","TT_Gym_BenchPress","TT_Physio_Lie",
)


@dataclass(frozen=True)
class Activity:
    furniture: str
    steps: int
    position: tuple
    yaw: int = 0  # Blender Z rotation; mirrored when reporting Unity yaw.
    station: str = ""

    @property
    def path(self):
        group = ("TournamentHall" if self.furniture == "SpectatorStand" else
                 "RoomFurniture" if self.furniture in {"ExerciseBike","CafeTable","WeightBench","TreatmentBed"} else
                 "ClubItems")
        return ART/group/"export"/f"{self.furniture}.fbx"

    @property
    def placement(self):
        return Matrix.Translation(self.position) @ Matrix.Rotation(math.radians(self.yaw),4,"Z")


ACTIVITIES = {
    BIKE: Activity("ExerciseBike", 40, (0,-.250,0), station="saddle"),
    RUN: Activity("Treadmill", 24, (0,-.880,0), station="running belt"),
    CLAP: Activity("SpectatorStand", 60, (*FRONT_SEAT["position_xyz_m"][:2],0), station="front row, centre, row 1 column 3"),
    CHEER: Activity("SpectatorStand", 75, (*FRONT_SEAT["position_xyz_m"][:2],0), station="front row, centre, row 1 column 3"),
    CAFE: Activity("CafeTable", 150, (0,-.120,0), station="near chair, chair 1"),
    DESK: Activity("ComputerDesk", 125, (0,-.950,0), 180, "desk chair"),
    ROW: Activity("Rower", 65, (-.450,-.275,0), 90, "root anchored beneath the parked stock seat"),
    DUMB: Activity("DumbbellRack", 85, (0,-.970,0), 180, "0.47 m in front of the rack"),
    PRESS: Activity("WeightBench", 80, (0,-.763,0), station="head towards rack uprights, feet towards pad end"),
    LIE: Activity("TreatmentBed", 125, (-.050,-.350,0), 90, "head towards pillow, feet towards free end"),
}
SITTING = {CLAP,CHEER,CAFE,DESK}
CHAIN = ("pelvis","spine_01","spine_02","spine_03","clavicle_l","clavicle_r","neck_01","head")
CUP = "Cup"
GRIP_L, GRIP_R = "Dumbbell_L", "Dumbbell_R"
RACK_BAR_LOCAL = Vector((0,.608,1.093))
CUP_REST = Vector((-.118,-.357,.798))
SHOE_CENTRE = Vector((0,-.068,0))
SEAT_TOP = {BIKE:.85, CLAP:.45,CHEER:.45,CAFE:.45,DESK:.45,ROW:.439}
SEAT_CORRECTION = {BIKE:.028, CLAP:0,CHEER:0,CAFE:0,DESK:.004,ROW:-.012}
DIGITS = ("thumb","index","middle","ring","pinky")


def rad(degrees):
    return math.radians(degrees)


def rx(degrees):
    return Quaternion((1,0,0),rad(degrees))


def rz(degrees):
    return Quaternion((0,0,1),rad(degrees))


def sample(values, t):
    return spline([(u,Vector(v)) for u,v in values],t)


def curve(values, t):
    return sample([(x,(y,0)) for x,y in values],t).x


def stage_gate(t, start, attack, release, end):
    return smooth((t-start)/(attack-start))*smooth((end-t)/(end-release))


def room_rig():
    rig, mesh = load_member()
    sc = bpy.context.scene
    sc.render.fps = FPS
    sc.unit_settings.system = "METRIC"
    root = rig.pose.bones["Root"]
    # The source rig's bind root is 0.444 mm below Z=0.
    root.location.z = -root.bone.head_local.z
    update()
    return rig, mesh, snapshot(rig)


def move_bone(rig, name, position, orientation):
    mat = orientation.to_matrix().to_4x4()
    mat.translation = position
    rig.pose.bones[name].matrix = mat
    update()


def solve_chain(rig, rest, upper, lower, target, bend, roll=None):
    """Two-link IK without length scaling, prebaked in the final animation."""
    a, b = rig.pose.bones[upper], rig.pose.bones[lower]
    start = a.head.copy()
    v = Vector(target)-start
    u = v.normalized()
    long, short = a.bone.length, b.bone.length
    length = max(abs(long-short)+.001,min(v.length,long+short-.0002))
    projected = (long*long-short*short+length*length)/(2*length)
    bend = Vector(bend)
    direction = (bend-u*u.dot(bend)).normalized()
    elbow = start+u*projected+direction*math.sqrt(max(0,long*long-projected*projected))
    for bone, axis in ((a,elbow-start),(b,start+u*length-elbow)):
        source = rest[bone.name].to_quaternion()
        if roll:
            source = roll @ source
        set_rotation(rig,bone.name,(source @ Vector((0,1,0))).rotation_difference(axis.normalized()) @ source)
    return abs(v.length-length)


def pelvis_pose(rig, rest, hip, lean, yaw=0, torso_rotation=None):
    pitch = torso_rotation if torso_rotation is not None else lean
    for name, gain in zip(CHAIN,(1.,.34,.66,.94,.98,.98,.72,.44)):
        rotate = rx(lean if name=="pelvis" else pitch*gain)
        delta = rz(yaw*gain) @ rotate
        pose = delta @ rest[name].to_quaternion()
        if name == "pelvis":
            move_bone(rig,name,hip,pose)
        else:
            set_rotation(rig,name,pose)


def setting_hand(rig, rest, side, target, fingers, palm, curl, pole=None, override=None):
    s = 1 if side == "l" else -1
    name = "hand_"+side
    src_fingers, _, src_palm, *_ = hand_anatomy(rig,side)
    q = (axes(fingers,palm) @ axes(src_fingers,src_palm).inverted()).to_quaternion()
    err = solve_chain(rig,rest,"upperarm_"+side,"lowerarm_"+side,target,
                      pole if pole is not None else (s*.68,.56,-.44),roll=override)
    set_rotation(rig,name,q)
    for digit in DIGITS:
        for i, angle in enumerate((48,69,44),1):
            b = rig.pose.bones[f"{digit}_0{i}_{side}"]
            b.rotation_quaternion = rx(angle*curl if digit != "thumb" else angle*curl*.32)
    update()
    return err


def shoe(rig, rest, side, sole, pitch=0, yaw=0, bend=(0,-1,.12), roll=None, toe_pitch=0):
    direction = rz(yaw) @ rx(pitch)
    foot, toe = "foot_"+side,"ball_"+side
    offset = SHOE_CENTRE.copy()
    offset.z = .001
    offset -= Vector((0,0,rest[foot].translation.z))
    ankle = Vector(sole)-direction @ offset
    err = solve_chain(rig,rest,"thigh_"+side,"calf_"+side,ankle,bend,roll=roll)
    set_rotation(rig,foot,direction @ rest[foot].to_quaternion())
    set_rotation(rig,toe,direction @ rx(toe_pitch) @ rest[toe].to_quaternion())
    return err


def seat_rest_angles(ref):
    angles = {}
    for name in ("pelvis","spine_01","spine_02","spine_03"):
        v = Vector(ref["bones"][name]["tail"])-Vector(ref["bones"][name]["head"])
        angles[name] = math.degrees(math.atan2(-v.y,v.z))
    return angles


def seated_torso(rig, rest, ref_angles, hip, lean=0, yaw=0):
    for name, gain in zip(CHAIN,(.12,.34,.68,1,1,1,.62,.36)):
        if name in ref_angles:
            old_dir = rest[name].to_3x3() @ Vector((0,1,0))
            pitch = ref_angles[name] - math.degrees(math.atan2(-old_dir.y,old_dir.z))
        else:
            pitch = 10*gain
        q = rz(gain*yaw) @ rx(pitch+gain*lean) @ rest[name].to_quaternion()
        if name == "pelvis":
            move_bone(rig,name,hip,q)
        else:
            set_rotation(rig,name,q)


def seated_neutral(rig, rest, angles, name, lean=0, yaw=0):
    hip_y = {CLAP:.008,CHEER:.008,CAFE:-.015,DESK:-.036}[name]
    hip = Vector((0,hip_y,SEAT_TOP[name]+.097+SEAT_CORRECTION[name]))
    seated_torso(rig,rest,angles,hip,lean,yaw)
    floor = FRONT_SEAT["step_z_m"] if name in (CLAP,CHEER) else 0
    foot_y = -.237 if name in (CLAP,CHEER) else (-.314 if name==CAFE else -.312)
    return hip, {side:shoe(rig,rest,side,(s*.133,foot_y,floor+.008),0,s*7)
                 for side,s in (("l",1),("r",-1))}


def seated_hands(rig, rest, hands, strength=0, fingers=(0,-.64,.77), palm=None, curl=.16):
    errors = {}
    for side,s in (("l",1),("r",-1)):
        at_rest = Vector((s*.139,-.223,.635))
        digits = Vector((s*.010,-.86,-.45)).lerp(Vector(fingers),strength)
        face = Vector((0,.08,-1)).lerp(Vector(((-s,0,0) if palm is None else palm)),strength)
        errors[side] = setting_hand(rig,rest,side,at_rest.lerp(Vector(hands[side]),strength),digits,face,curl)
    return errors


def bike_targets(t):
    angle = t*math.tau
    values = {}
    for side,s in (("l",1),("r",-1)):
        y = s*(.117*math.cos(angle)-.055*math.sin(angle))
        z = s*(.117*math.sin(angle)+.055*math.cos(angle))
        values[side] = Vector((s*.156,-.155+y,.4250+z))
    return values


def run_targets(t):
    targets = {}
    for side,s,offset in (("l",1,0),("r",-1,.5)):
        phase = (offset+t)%1
        strike = .405
        if phase < strike:
            p = phase/strike
            y = -.268+.484*p
            pitch = curve([(0,-8),(.24,0),(.72,4),(1,21)],p)
            lift = .052*math.sin(rad(abs(pitch)))
            planted = True
        else:
            p = (phase-strike)/(1-strike)
            y = curve([(0,.216),(.16,.274),(.48,.096),(.79,-.193),(1,-.268)],p)
            lift = .153*math.sin(math.pi*p)**1.37+.018*(1-p)+.007*p
            pitch = curve([(0,21),(.28,18),(.66,2),(1,-8)],p)
            planted = False
        targets[side] = (Vector((s*.101,y,.266+lift)),pitch,planted)
    return targets


def row_state(t):
    # Legs drive first. Trunk opens during the drive, then elbows close.
    distance, lean, handle, z = sample([
         (0,(.529,23,.947,.672)),(.10,(.552,22,.983,.670)),
         (.25,(.350,16,.812,.663)),(.40,(.250,0,.566,.683)),
         (.51,(.195,-10,.330,.728)),(.58,(.200,-8,.356,.723)),
         (.69,(.251,1,.568,.661)),(.83,(.287,16,.745,.653)),
         (.94,(.470,22,.907,.661)),(1,(.529,23,.947,.672)),
    ],t)
    return distance,lean,Vector((0,-handle,z))


def press_bar(t):
    height = curve([(0,.984),(.14,.957),(.43,.800),(.49,.799),
                    (.72,.960),(.86,.994),(1,.984)],t)
    depth = curve([(0,.479),(.15,.468),(.43,.353),(.49,.349),
                   (.72,.447),(.86,.466),(1,.479)],t)
    return Vector((0,depth,height))


def cup_pose(t, rig):
    if t<.24 or t>.72:
        return CUP_REST.copy(),Quaternion()
    hand = rig.pose.bones["hand_r"]
    pivot = hand.matrix @ hand_prop_offset(rig,"r",CUP)
    if t<.31:
        blend = smooth((t-.24)/.07)
    elif t>.62:
        blend = smooth((.72-t)/.10)
    else:
        blend = 1.
    tilt = rx(-41*stage_gate(t,.345,.42,.49,.56))
    return CUP_REST.lerp(pivot,blend),tilt


def palm_local(rig, side, thickness=.011):
    _,_,palm,_,middle,_ = hand_anatomy(rig,side)
    return middle*.68+palm*thickness


def hand_prop_offset(rig, side, prop):
    return palm_local(rig,side,.024 if prop==CUP else .022)


def prop_axes(rig, side):
    fingers, across, normal, *_ = hand_anatomy(rig,side)
    return axes(across,normal).to_quaternion()


def pose(rig, rest, angles, name, t):
    for bone in rig.pose.bones:
        bone.matrix_basis = Matrix.Identity(4)
    rig.pose.bones["Root"].location.z = -rig.data.bones["Root"].head_local.z
    update()
    errors = {}
    if name == BIKE:
        phase = math.tau*t
        pelvis_pose(rig,rest,(.010*math.sin(phase),-.036, .941+SEAT_CORRECTION[name]),22,
                    1.8*math.sin(phase),32+1.5*math.cos(phase))
        for side,s in (("l",1),("r",-1)):
            sole = bike_targets(t)[side]
            errors["foot_"+side] = shoe(rig,rest,side,sole,0,-s*3,(s*.08,-1,.04))
            errors["hand_"+side] = setting_hand(rig,rest,side,(s*.193,-.381,1.107),
                                               (s*.04,-.94,-.21),(0,0,-1),.98)
    elif name == RUN:
        phase = math.tau*t
        height = .260+.739+.024*math.cos(phase*2+.28)
        pelvis_pose(rig,rest,(.015*math.cos(phase),-.026,height),6,
                    9*math.sin(phase+.3),10)
        for side,s in (("l",1),("r",-1)):
            sole, pitch, _ = run_targets(t)[side]
            errors["foot_"+side] = shoe(rig,rest,side,sole,pitch,s*3,(s*.09,-1,.05))
            swing = s*math.sin(phase+.40)
            errors["hand_"+side] = setting_hand(rig,rest,side,(s*(.226+.021*swing),-.231+.160*swing,height+.116+.080*-swing),
                                               (s*.015,-.86,.42),(0,0,-1),.45,(s*.44,.65,-.66))
    elif name in SITTING:
        lean = yaw = 0
        if name == CLAP:
            active = stage_gate(t,.03,.20,.78,.96)
            lean = 6*active
        elif name == CHEER:
            active = stage_gate(t,.04,.32,.61,.91)
            lean = -3*active
        elif name == CAFE:
            active = stage_gate(t,.075,.22,.71,.83)
            lean = 5*active - 3*stage_gate(t,.37,.45,.52,.62)
            yaw = 13*stage_gate(t,.74,.88,.90,.99)-5*stage_gate(t,.06,.24,.63,.79)
        else:
            active = stage_gate(t,.025,.17,.85,.98)
            lean = 12*active
            yaw = 7*stage_gate(t,.54,.63,.69,.76)
        _, errors = seated_neutral(rig,rest,angles,name,lean,yaw)
        if name == CLAP:
            # Three contacts with quick closes and wider, slower re-opens.
            gap = curve([(0,.12),(.23,.115),(.29,.048),(.38,.132),(.46,.048),
                         (.55,.134),(.63,.048),(.75,.134),(1,.134)],t)
            level = 1.006+.012*math.sin(math.tau*t*3)
            hands = {"l":(gap,-.303,level),"r":(-gap,-.302,level-.012)}
            errors.update({f"hand_{k}":v for k,v in seated_hands(rig,rest,hands,active,(0,-.54,.84),curl=.04).items()})
        elif name == CHEER:
            lift = sample([(0,(.23,-.24,.80)),(.18,(.275,-.282,1.045)),(.32,(.292,-.189,1.354)),
                           (.44,(.261,-.217,1.391)),(.54,(.351,-.215,1.318)),
                           (.65,(.282,-.218,1.364)),(.80,(.269,-.226,1.074)),(1,(.23,-.24,.80))],t)
            hands = {"l":tuple(lift),"r":(-lift.x,lift.y+.032,lift.z-.036)}
            errors.update({f"hand_{k}":v for k,v in seated_hands(rig,rest,hands,active,(0,-.18,.98),(0,-1,0),.55).items()})
        elif name == CAFE:
            # Lower the cup to exactly the same spot before releasing.
            wrist = sample([(0,(-.145,-.223,.635)),(.115,(-.176,-.116,.731)),(.165,(-.191,-.161,.829)),
                            (.235,(-.163,-.317,.796)),(.31,(-.163,-.317,.799)),
                            (.40,(-.112,-.249,1.050)),(.48,(-.105,-.229,1.056)),
                            (.55,(-.138,-.273,.962)),(.65,(-.163,-.317,.799)),
                            (.72,(-.163,-.317,.807)),(.766,(-.172,-.130,.810)),(.817,(-.155,-.106,.699)),(.88,(-.151,-.198,.643)),
                            (1,(-.145,-.223,.635))],t)
            hand_weight = stage_gate(t,.065,.185,.73,.89)
            left = Vector((.141,-.223,.635)).lerp(Vector((.151,-.265,.666)),active*.43)
            errors["hand_l"] = setting_hand(rig,rest,"l",left,(0,-.86,-.45),(0,0,-1),.16)
            direction = Vector((0,-.88,-.43)).lerp(Vector((.17,-.93,.32)),hand_weight)
            normal = Vector((0,0,-1)).lerp(Vector((1,0,0)),hand_weight)
            errors["hand_r"] = setting_hand(rig,rest,"r",wrist,direction,normal,.12+.68*hand_weight,(-.63,.43,-.65))
            if t>.78:
                set_rotation(rig,"head",rz(yaw) @ rx(4) @ rest["head"].to_quaternion())
        else:
            reach = stage_gate(t,.121,.207,.828,.909)
            lift = stage_gate(t,.038,.115,.914,.984)
            for side,s,phase in (("l",1,0),("r",-1,1.65)):
                tap = math.sin(math.tau*8*t+phase)
                lateral = math.sin(math.tau*2.7*t+phase)*.020
                wrist = Vector((s*.139,-.223,.635)).lerp(
                    Vector((s*.101+lateral,-.423+.012*math.cos(math.tau*3*t+phase),.849+.004*tap)),reach)
                wrist.z = .635+.214*lift+.004*tap*reach
                fingers = Vector((0,-.87,-.45)).lerp(Vector((0,-.95,-.22)),lift)
                errors["hand_"+side] = setting_hand(rig,rest,side,wrist,fingers,(0,0,-1),.11+.10*tap*reach)
            up = stage_gate(t,.54,.62,.67,.76)
            set_rotation(rig,"head",rz(9*up) @ rx(12-24*up) @ rest["head"].to_quaternion())
    elif name == ROW:
        distance,lean,bar = row_state(t)
        pelvis_pose(rig,rest,(0,-distance,.439+.098+SEAT_CORRECTION[name]),5+.28*lean,
                    1.0*math.sin(math.tau*t),lean)
        for side,s in (("l",1),("r",-1)):
            # Plates increase in height towards the flywheel.
            errors["foot_"+side] = shoe(rig,rest,side,(s*.134,-.948,.333),-41,0,(s*.08,-1,.19))
            errors["hand_"+side] = setting_hand(rig,rest,side,(s*.119,bar.y+.045,bar.z+.014),
                                               (0,-.92,-.34),(0,0,-1),.94,(s*.64,.30,-.69))
    elif name == DUMB:
        left = stage_gate(t,.42,.67,.72,.97)
        right = stage_gate(t,.03,.25,.31,.57)
        pelvis_pose(rig,rest,(.015*(left-right),-.003,.804+.007*(left+right)),1,4*(right-left),2)
        for side,s,bend in (("l",1,left),("r",-1,right)):
            errors["foot_"+side] = shoe(rig,rest,side,(s*.146,-.075,.006),0,s*9)
            wrist = (s*(.249-.038*bend),-.121-.144*math.sin(math.pi*bend*.79),.833+.352*bend)
            direction = (0,-.39-.45*bend,-.92+1.18*bend)
            errors["hand_"+side] = setting_hand(rig,rest,side,wrist,direction,(0,-.82,.57),.88,(s*.75,.42,-.49))
    else:
        is_press = name == PRESS
        breathe = .5-.5*math.cos(math.tau*t*(2 if is_press else 1))
        base = .45 if is_press else .62
        hip = Vector((0,-.028 if is_press else 0,base+.116))
        for bone_name in CHAIN:
            pitch = -90
            if bone_name in ("spine_01","spine_02","spine_03"):
                pitch = (-87.1 if is_press else -87.8)+1.0*breathe
            if not is_press and bone_name in ("neck_01","head"):
                pitch = -56 if bone_name=="neck_01" else -63
            q = rx(pitch) @ rest[bone_name].to_quaternion()
            if bone_name == "pelvis":
                move_bone(rig,bone_name,hip,q)
            else:
                set_rotation(rig,bone_name,q)
        bar = press_bar(t) if is_press else None
        for side,s in (("l",1),("r",-1)):
            sole = (s*.308,-.510,.006) if is_press else (s*.116,-.697,.702)
            errors["foot_"+side] = shoe(rig,rest,side,sole,5 if is_press else -57,s*8,
                                      (s*(.55 if is_press else .08),-.27,1),roll=rx(-90))
            if is_press:
                errors["hand_"+side] = setting_hand(rig,rest,side,(s*.239,bar.y+.015,bar.z-.044),
                                                   (0,-.20,.98),(0,-1,0),.92,(s*.96,-.15,-.12),rx(-90))
            else:
                errors["hand_"+side] = setting_hand(rig,rest,side,(s*.185,.018,base+.088),
                                                   (s*.02,-.99,.13),(0,0,1),.21,(s*.82,-.06,.22),rx(-90))
    update()
    return errors


def mechanical_transforms(name, t):
    if name == BIKE:
        targets, initial = bike_targets(t), bike_targets(0)
        values = {f"pedal_{side}":Matrix.Translation(targets[side]-initial[side]) for side in targets}
        centre = Vector((0,-.155,.398))
        spin = Matrix.Translation(centre) @ Matrix.Rotation(t*math.tau,4,"X") @ Matrix.Translation(-centre)
        values.update(crank_l=spin, crank_r=spin)
        return values
    if name == ROW:
        dist, _, bar = row_state(t)
        # Stock FBX has the loose handle parked at the flywheel and seat at the rear.
        return {"row_seat":Matrix.Translation((0,-dist,0)), "row_handle":Matrix.Translation(bar-Vector((0,-1.126,.484)))}
    if name == PRESS:
        return {"bench_bar":Matrix.Translation(press_bar(t)-RACK_BAR_LOCAL)}
    return {}


def component_label(furniture, lo, hi):
    """Identify disconnected stock assemblies by model-space bounds."""
    centre = (lo+hi)*.5
    width, length, height = hi-lo
    if furniture=="ExerciseBike":
        if .09<abs(centre.x)<.22 and .335<centre.z<.505 and width>.08 and .083<length<.098:
            return "pedal_l" if centre.x>0 else "pedal_r"
        if .105<abs(centre.x)<.13 and .340<centre.z<.455 and .10<length<.16 and width<.075:
            return "crank_l" if centre.x>0 else "crank_r"
    if furniture=="Rower":
        if -.50<centre.x<-.40 and .345<centre.z<.45 and .15<width<.29 and length>.10:
            return "row_seat"
        if .651<centre.x<.702 and .462<centre.z<.509 and length>.30:
            return "row_handle"
    if furniture=="WeightBench":
        if (width>1.3 and 1.07<centre.z<1.12) or (.50<abs(centre.x)<.67 and 1.07<centre.z<1.12 and height>.075):
            return "bench_bar"
    return "fixed"


def mesh_components(obj, model_matrix, furniture):
    """Return original faces grouped by moving assembly. Preserve the stock material."""
    verts = [model_matrix @ v.co for v in obj.data.vertices]
    remaining = set(range(len(verts)))
    edges = [[] for _ in verts]
    for e in obj.data.edges:
        a,b = e.vertices
        edges[a].append(b)
        edges[b].append(a)
    label = {}
    while remaining:
        group = [remaining.pop()]
        for idx in group:
            for neighbour in edges[idx]:
                if neighbour in remaining:
                    group.append(neighbour)
                    remaining.remove(neighbour)
        points = [verts[i] for i in group]
        lo,hi = (Vector([fn(v[k] for v in points) for k in range(3)]) for fn in (min,max))
        part = component_label(furniture,lo,hi)
        label.update((i,part) for i in group)
    parts = {}
    for face in obj.data.polygons:
        parts.setdefault(label[face.vertices[0]],[]).append(list(face.vertices))
    return verts, parts


def import_review_furniture(spec, display=False):
    """Read the real exported FBX. Preview geometry lives only in this Blender session."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(spec.path),use_anim=False)
    bpy.context.scene.render.fps = FPS
    imported = set(bpy.data.objects)-before
    pivot = next(o for o in imported if o.type=="EMPTY")
    relative = spec.placement.inverted()
    objects, triangles = {}, {}
    for obj in sorted(imported,key=lambda o:o.name):
        if obj.type != "MESH":
            continue
        coords, parts = mesh_components(obj,obj.matrix_world,spec.furniture)
        for part, polygons in parts.items():
            used = sorted({i for face in polygons for i in face})
            index = {v:i for i,v in enumerate(used)}
            points = [relative @ coords[i] for i in used]
            faces = [[index[i] for i in face] for face in polygons]
            triangles.setdefault(part,[]).append((points,faces))
            if display:
                mesh = bpy.data.meshes.new(obj.name+" "+part)
                mesh.from_pydata(points,[],faces)
                mesh.materials.append(obj.data.materials[0])
                for p in mesh.polygons:
                    p.use_smooth = len(p.vertices)==4 and part not in {"bench_bar","row_handle"}
                copy = bpy.data.objects.new(mesh.name,mesh)
                bpy.context.collection.objects.link(copy)
                objects.setdefault(part,[]).append(copy)
    child_names = sorted(o.name for o in imported if o.type=="MESH")
    assert pivot.matrix_world.translation.length < 1e-5, pivot.matrix_world
    for obj in imported:
        bpy.data.objects.remove(obj,do_unlink=True)
    bvh = {}
    for part, chunks in triangles.items():
        vertices, faces = [],[]
        for points, polygons in chunks:
            faces.extend([[len(vertices)+idx for idx in face] for face in polygons])
            vertices.extend(points)
        bvh[part] = BVHTree.FromPolygons(vertices,faces,all_triangles=False)
    return bvh, objects, child_names


def group_arrays(mesh):
    names = {vg.index:vg.name for vg in mesh.vertex_groups}
    group = {}
    for side in ("r","l"):
        for label,prefixes in (("shoe",("foot","ball")),("hand",("hand",*DIGITS))):
            mask = [i for i,v in enumerate(mesh.data.vertices)
                    if sum(g.weight for g in v.groups if names[g.group].endswith("_"+side)
                           and names[g.group].startswith(prefixes)) > .54]
            group[label+"_"+side] = np.asarray(mask,dtype=np.int32)
    group["hip"] = np.asarray([i for i,v in enumerate(mesh.data.vertices)
                               if v.co.z>.697 and sum(g.weight for g in v.groups
                               if names[g.group].startswith(("pelvis","thigh_")))> .63],dtype=np.int32)
    group["torso"] = np.asarray([i for i,v in enumerate(mesh.data.vertices)
                               if .91<v.co.z<1.29 and v.co.y>.02 and abs(v.co.x)<.13],dtype=np.int32)
    group["head"] = np.asarray([i for i,v in enumerate(mesh.data.vertices)
                               if v.co.z>1.431 and v.co.y>.017 and abs(v.co.x)<.081],dtype=np.int32)
    return group


def coords(mesh):
    ev = mesh.evaluated_get(bpy.context.evaluated_depsgraph_get())
    evaluated = ev.to_mesh()
    arr = np.empty(len(evaluated.vertices)*3,dtype=np.float32)
    evaluated.vertices.foreach_get("co",arr)
    ev.to_mesh_clear()
    return arr.reshape(-1,3)


def above_surface(tree, pts, transform=None, expected=None, inclined=False):
    # Sum projections in the frame of the real, optionally translated FBX component.
    inverse = transform.inverted() if transform is not None else None
    samples = []
    for p in pts:
        v = Vector(p)
        if inverse:
            v = inverse @ v
        limit = .108 if inclined else .085
        hit, normal, _, distance = tree.ray_cast(v+Vector((0,0,limit)),(0,0,-1),2*limit)
        check_z = (expected if transform is None else expected-transform.translation.z) if expected is not None else None
        if hit is not None and normal.z>.42 and (check_z is None or abs(hit.z-check_z)<(.074 if inclined else .010)):
            samples.append((limit-distance)*-1)
    return min(samples) if samples else None


def near_component(tree, pts, transform=None):
    inverse = transform.inverted() if transform is not None else None
    min_dist = .20
    for v in pts:
        p = Vector(v)
        if inverse:
            p = inverse @ p
        near, normal, _, distance = tree.find_nearest(p, .20)
        if distance is not None:
            min_dist = min(min_dist,distance)
    return min_dist


def support_samples(name, t, rig, arr, groups, trees):
    fixed = trees["fixed"]
    mechanical = mechanical_transforms(name,t)
    values = {}
    if name in SEAT_TOP:
        selector = "row_seat" if name == ROW else "fixed"
        values["hip_to_seat"] = above_surface(trees[selector],arr[groups["hip"]],mechanical.get(selector),SEAT_TOP[name])
    if name in (PRESS,LIE):
        pad = .45 if name==PRESS else .62
        values["back_to_pad"] = above_surface(fixed,arr[groups["torso"]],expected=pad)
        values["hip_to_pad"] = above_surface(fixed,arr[groups["hip"]],expected=pad)
        if name==LIE:
            values["head_to_pillow"] = above_surface(fixed,arr[groups["head"]],expected=.677)
    for side in ("l","r"):
        shoe_pts = arr[groups["shoe_"+side]]
        hand_pts = arr[groups["hand_"+side]]
        if name==BIKE:
            key = "pedal_"+side
            values[key] = above_surface(trees[key],shoe_pts,mechanical[key],bike_targets(t)[side].z-.011)
            # Narrow the handlebar QA to the rubber grip next to each wrist.
            wrist = rig.pose.bones["hand_"+side].head
            local_pts = hand_pts[(hand_pts[:,2]>1.042)&(hand_pts[:,2]<1.150)&
                                 (abs(hand_pts[:,0]-wrist.x)<.045)&(hand_pts[:,1]<-.379)]
            values["handle_"+side] = near_component(fixed,local_pts)
        elif name==RUN and run_targets(t)[side][2]:
            values["belt_"+side] = above_surface(fixed,shoe_pts,expected=.260)
        elif name==ROW:
            values["footplate_"+side] = above_surface(fixed,shoe_pts,expected=.324,inclined=True)
            values["row_handle_"+side] = near_component(trees["row_handle"],hand_pts,mechanical["row_handle"])
        elif name==PRESS:
            values["bar_"+side] = near_component(trees["bench_bar"],hand_pts,mechanical["bench_bar"])
        elif name==DESK and (.216<t<.52 or .71<t<.821):
            fingers = hand_pts[hand_pts[:,1]<-.439]
            values["keyboard_"+side] = above_surface(fixed,fingers,expected=.771)
        if name==LIE:
            values["heel_"+side] = above_surface(fixed,shoe_pts,expected=.620)
        if name in (CLAP,CHEER):
            values["step_"+side] = above_surface(fixed,shoe_pts,expected=FRONT_SEAT["step_z_m"])
        elif name in (CAFE,DESK,DUMB,PRESS):
            values["floor_"+side] = float(shoe_pts[:,2].min())
        if name==DUMB:
            hand = rig.pose.bones["hand_"+side].matrix
            centre = hand @ hand_prop_offset(rig,side,GRIP_R)
            axis = hand.to_quaternion() @ prop_axes(rig,side) @ Vector((0,0,1))
            delta = hand_pts-np.array(centre)
            axial = delta @ np.array(axis)
            radial = np.linalg.norm(delta-axial[:,None]*np.array(axis),axis=1)
            surface = np.hypot(abs(radial-.013),np.maximum(0,abs(axial)-.063))
            values["dumbbell_grip_"+side] = float(surface.min())
        if name==CAFE and side=="r":
            centre, tilt = cup_pose(t,rig)
            if t<=.24 or t>=.72:
                values["cup_to_table"] = above_surface(fixed,[centre+Vector((0,0,-.0465))],expected=.750)
            if .32<t<.61:
                delta = hand_pts-np.array(centre)
                axes_inv = (tilt.inverted().to_matrix())
                local = delta @ np.array(axes_inv).T
                surface = np.hypot(abs(np.linalg.norm(local[:,:2],axis=1)-.032),np.maximum(0,abs(local[:,2])-.0465))
                values["cup_grip"] = float(surface.min())
    if name==CLAP and any(abs(t-u)<.012 for u in (.29,.46,.63)):
        left = arr[groups["hand_l"]]
        right = arr[groups["hand_r"]]
        distance = np.linalg.norm(left[:,None,:]-right[None,:,:],axis=2).min()
        values["paired_hand_contact"] = float(distance)
    return values


def motion_checks(rig,mesh,action,name,trees,groups):
    scene = bpy.context.scene
    steps = ACTIVITIES[name].steps
    assign(rig,action)
    scene.frame_set(1)
    start = snapshot(rig)
    roots = []
    supports = {}
    other = {"max_below_model_floor_m":0.0,"max_body_vertex_overlap_depth_m":0.0}
    inverse_static = Matrix.Identity(4)
    for f in range(1,steps+2):
        t = (f-1)/steps
        scene.frame_set(f)
        arr = coords(mesh)
        roots.append(rig.pose.bones["Root"].head.copy())
        other["max_below_model_floor_m"]=max(other["max_below_model_floor_m"],float(-arr[:,2].min()))
        for key,value in support_samples(name,t,rig,arr,groups,trees).items():
            supports.setdefault(key,[]).append(value)
        if f==1 or (f-1)%4==0:
            # Closest-face signed distance is a conservative penetration screen,
            # backed by inspection of both rendered views.
            for part, tree in trees.items():
                inverse = mechanical_transforms(name,t).get(part,inverse_static).inverted()
                for pt in arr[::4]:
                    p = inverse @ Vector(pt)
                    near,normal,_,dist = tree.find_nearest(p,.065)
                    if dist is not None and (p-near).dot(normal)<-.85*dist:
                        if dist>other["max_body_vertex_overlap_depth_m"]:
                            other.update(max_body_vertex_overlap_depth_m=dist,
                                         overlap_at_frame=f, overlap_part=part,
                                         overlap_body_vertex_blender_m=[float(x) for x in pt])
    end = snapshot(rig)
    useful = {}
    for key, values in supports.items():
        data = [v for v in values if v is not None]
        useful[key] = dict(min_m=min(data,default=None),max_m=max(data,default=None),
                           samples=len(values),missing_rays=len(values)-len(data))
    pass_contacts = all(data["missing_rays"]==0 and max(abs(data["min_m"]),abs(data["max_m"]))<=.020
                        for data in useful.values())
    seated = None
    if name in SITTING:
        def thigh_angle(side):
            v = start["thigh_"+side].to_3x3() @ Vector((0,1,0))
            return math.degrees(math.asin(v.z))
        seated = {"pelvis_height_m":start["pelvis"].translation.z,
                  "thigh_angle_deg":{s:thigh_angle(s) for s in ("l","r")}}
    return dict(frames=[1,steps+1],fps=FPS,duration_s=steps/FPS,root_drift_m=foot_diameter(roots),
                root_height_m=roots[0].z,seam=difference(start,end),contacts=useful,contacts_within_2cm=pass_contacts,
                seated_reference_fit=seated,**other)


def verify(paths, report):
    hierarchy = None
    for name, path in [("reference",REFERENCE),*paths.items()]:
        bpy.ops.wm.read_homefile(use_empty=True)
        scene = bpy.context.scene
        scene.render.fps = FPS
        bpy.ops.import_scene.fbx(filepath=str(path),use_anim=True)
        rigs = [ob for ob in scene.objects if ob.type=="ARMATURE"]
        assert len(rigs)==1
        rig = rigs[0]
        bones = {b.name:b.parent.name if b.parent else None for b in rig.data.bones}
        if name=="reference":
            hierarchy = bones
            continue
        assert bones==hierarchy and len(bones)==53 and not any(o.type=="MESH" for o in scene.objects)
        acts = list(bpy.data.actions)
        assert len(acts)==1 and acts[0].name.endswith(name)
        first,last = map(round,acts[0].frame_range)
        assert last-first==ACTIVITIES[name].steps and fbx_header_fps(path)==FPS
        assign(rig,acts[0])
        scene.frame_set(first)
        initial = snapshot(rig)
        root = rig.matrix_world @ rig.pose.bones["Root"].head
        drift = 0
        for f in range(first,last+1):
            scene.frame_set(f)
            drift = max(drift,(rig.matrix_world @ rig.pose.bones["Root"].head-root).length)
        seam = difference(initial,snapshot(rig))
        assert drift<1e-5 and abs(root.z)<1e-5 and seam["rotation_deg"]<1, (name,drift,root,seam)
        report[name]["fbx"] = dict(fps=FPS,frames=[first,last],action=acts[0].name,actions=1,bones=53,
                                   hierarchy_matches_rally=True,bytes=path.stat().st_size,
                                   root_drift_m=drift,root_height_m=root.z,seam=seam)


def use_metadata(rig,names,parts):
    rows = []
    for name in names:
        spec = ACTIVITIES[name]
        entry = dict(clip=name,furniture=spec.furniture,position=unity(Vector(spec.position)),
                     yaw=-spec.yaw,station=spec.station,loop=True,duration_s=spec.steps/FPS)
        if name in (BIKE,ROW,PRESS,RUN):
            entry["moving_parts"] = {key:{"separate_existing_fbx_child":False} for key in parts[name]}
            if name==RUN:
                entry["moving_parts"]["belt"] = {"separate_existing_fbx_child":False,"motion":"scroll toward runner's rear during stance"}
            else:
                entry["preview_part_clip_space_unity_transforms"] = {
                    part: [{"time_s":round(i/FPS,3),
                            "translation":unity(mechanical_transforms(name,i/spec.steps)[part].translation),
                            "rotation_x_degrees": (360*i/spec.steps if part.startswith("crank_") else 0)}
                           for i in range(spec.steps+1)]
                    for part in parts[name]
                }
        props = {}
        if name==CAFE:
            props["cup"] = dict(bone="hand_r",offset_blender_bone_local_m=list(hand_prop_offset(rig,"r",CUP)),
                                rest_on_table_clip_unity_m=unity(CUP_REST),attach_frame=37,detach_frame=109,
                                axis="Cup upright at placement, tilt about lateral axis through sip")
        if name==DUMB:
            for side in ("r","l"):
                q = prop_axes(rig,side)
                props["dumbbell_"+side] = dict(bone="hand_"+side,
                                              offset_blender_bone_local_m=list(hand_prop_offset(rig,side,GRIP_R)),
                                              rotation_blender_bone_local_wxyz=list(q),
                                              axis_blender_bone_local=list(q @ Vector((0,0,1))))
        if props:
            entry["held_props"] = props
        rows.append(entry)
    return dict(coordinate_system="Unity X right/Y up/Z forward, metres, yaw degrees; zero faces model +Z",
                character_root_height="floor; seated and lying height baked into pelvis",
                prop_offset_space="Use Blender bone-local vectors with the imported bone basis, or reconstruct from hand landmarks. Humanoid bone axes are avatar-specific.",
                clips=rows)


def build(names):
    REVIEW.mkdir(parents=True,exist_ok=True)
    hashes = {p:hashlib.sha256(p.read_bytes()).hexdigest() for p in
              {SOURCE,REFERENCE,UAL,STAND_SEATS,*(ACTIVITIES[n].path for n in names)}}
    ref = reference()
    angles = seat_rest_angles(ref)
    rig,mesh,rest = room_rig()
    qa = qa_body(mesh)
    groups = group_arrays(mesh)
    report,paths,parts = {},{},{}
    for name in names:
        spec = ACTIVITIES[name]
        trees, _, children = import_review_furniture(spec)
        parts[name] = sorted(set(trees)-{"fixed"})
        missing = set(mechanical_transforms(name,0))-set(parts[name])
        assert not missing, (name, missing, parts[name])
        print("BAKE",name,parts[name],flush=True)
        reach = {}
        def key(frame):
            errors = pose(rig,rest,angles,name,((frame-1)%spec.steps)/spec.steps)
            for k,v in errors.items():
                reach[k] = max(reach.get(k,0),v)
        action = make_action(rig,name,spec.steps+1,True,key)
        rec = motion_checks(rig,mesh,action,name,trees,groups)
        rec.update(stock_fbx_children=children,max_unreachable_wrist_or_ankle_target_m=reach,
                   staged_part_sources=parts[name])
        report[name] = rec
        print(name,json.dumps(rec),flush=True)
        paths[name] = export(rig,action,spec.steps+1)
    assign(rig,bpy.data.actions[names[0]])
    scene = bpy.context.scene
    scene.name = "Room Activities"
    scene.frame_start,scene.frame_end = 1,ACTIVITIES[names[0]].steps+1
    scene.frame_set(1)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(BLEND))
    USE.write_text(json.dumps(use_metadata(rig,names,parts),indent=2)+"\n")
    verify(paths,report)
    assert all(hashlib.sha256(p.read_bytes()).hexdigest()==digest for p,digest in hashes.items())
    (REVIEW/"checks.json").write_text(json.dumps(dict(clips=report, member_game_qa=qa, ual1_reference=ref,
                                                    ual1_sagittal_angles_deg=angles,blend_bytes=BLEND.stat().st_size,
                                                    input_sha256={str(p.relative_to(ART.parent)):s for p,s in hashes.items()},
                                                    contact_limit_m=.020,
                                                    contact_measurement="Signed sole/seat/pad ray gap or nearest grip mesh distance at authored frames",
                                                    overlap_measurement="Nearest-surface inward depth screen on each fourth vertex every fourth frame; inspect contact sheets"),indent=2)+"\n")


def material(name,colour):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*colour,1)
    return mat


def preview_cylinder(name,radius,depth,mat,parent=None,location=(0,0,0)):
    bpy.ops.mesh.primitive_cylinder_add(vertices=24,radius=radius,depth=depth)
    obj = bpy.context.object
    obj.name = name
    obj.parent = parent
    obj.location = location
    obj.data.materials.append(mat)
    return obj


def preview_prop(rig,name):
    if name==CAFE:
        mat = material("Review cup",(.19,.62,.60))
        return preview_cylinder(CUP,.032,.093,mat)
    if name==DUMB:
        out = {}
        dark = material("Review rubber",(.056,.076,.085))
        steel = material("Review steel",(.39,.45,.46))
        for side in ("r","l"):
            handle = preview_cylinder("Review dumbbell "+side,.013,.126,steel)
            for sign in (-1,1):
                preview_cylinder("Review bell",.052,.039,dark,handle,(0,0,.077*sign))
            out[side] = handle
        return out
    return None


def render(names):
    bpy.ops.wm.open_mainfile(filepath=str(BLEND))
    rig = bpy.data.objects["Member_A"]
    scene = bpy.context.scene
    camera = review_camera(232,250)
    scene.world.color = (.23,.255,.28)
    from build_rally_anims import box
    box("Studio floor",(0,0,-.034),(40,40,.066),(.25,.283,.305))
    frames = {BIKE:[0,.13,.26,.39,.51,.64,.78,1], RUN:[0,.13,.25,.38,.50,.63,.76,1],
              CLAP:[0,.22,.29,.38,.46,.63,.78,1],CHEER:[0,.14,.27,.39,.54,.66,.81,1],
              CAFE:[0,.16,.28,.40,.48,.62,.73,1],DESK:[0,.13,.25,.39,.63,.75,.91,1],
              ROW:[0,.16,.31,.46,.55,.69,.83,1],DUMB:[0,.13,.28,.45,.58,.71,.87,1],
              PRESS:[0,.16,.33,.48,.64,.76,.87,1],LIE:[0,.13,.25,.38,.50,.63,.76,1]}
    for name in names:
        spec = ACTIVITIES[name]
        _,objects,_ = import_review_furniture(spec,True)
        prop = preview_prop(rig,name)
        assign(rig,bpy.data.actions[name])
        if name in (PRESS,LIE):
            views = {"front":((.25,-3.6,2.1),(0,.14,.62),2.29),
                     "side":((3.7,-.6,1.54),(0,.07,.63),2.35)}
        elif name==RUN:
            views = {"front":((1.22,-4.0,2.50),(0,-.11,1.02),2.35),
                     "side":((4.3,-.13,1.89),(0,-.17,1.01),2.38)}
        elif name in SITTING:
            views = {"front":((1.05,-4.2,2.06),(0,-.09,.77),1.90),
                     "side":((3.95,-.35,1.63),(0,-.11,.70),1.92)}
        elif name==ROW:
            views = {"front":((1.0,-4.0,2.18),(0,-.24,.71),2.21),
                     "side":((4.15,-.34,1.63),(0,-.25,.67),2.51)}
        else:
            views = {"front":((.92,-4.0,2.13),(0,-.07,.79),2.13),
                     "side":((4.14,-.16,1.61),(0,-.08,.79),2.16)}
        def stage(view,frame):
            t = (frame-1)/spec.steps
            for part, matrix in mechanical_transforms(name,t).items():
                for obj in objects[part]:
                    obj.matrix_world = matrix
            if name==CAFE:
                prop.location,q = cup_pose(t,rig)
                prop.rotation_euler = q.to_euler()
            elif name==DUMB:
                for side,obj in prop.items():
                    hand = rig.pose.bones["hand_"+side].matrix
                    obj.location = hand @ hand_prop_offset(rig,side,GRIP_R)
                    obj.rotation_euler = (hand.to_quaternion() @ prop_axes(rig,side)).to_euler()
            camera_view(camera,*views[view])
        sheet(REVIEW,name,[1+round(spec.steps*x) for x in frames[name]],list(views),stage)
        for copies in objects.values():
            for obj in copies:
                bpy.data.objects.remove(obj,do_unlink=True)
        if isinstance(prop,dict):
            for obj in prop.values():
                for child in list(obj.children):
                    bpy.data.objects.remove(child,do_unlink=True)
                bpy.data.objects.remove(obj,do_unlink=True)
        elif prop:
            bpy.data.objects.remove(prop,do_unlink=True)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--render",action="store_true")
    parser.add_argument("--clip",choices=ACTIVITIES,action="append")
    args = parser.parse_args(sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else [])
    names = args.clip or list(ACTIVITIES)
    (render if args.render else build)(names)


if __name__=="__main__":
    run_and_exit(main)
