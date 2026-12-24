"""Build and check CHAR-008 action-only FBXs. --check reads FBXs, --render makes sheets."""
import argparse
import hashlib
import json
import math
from pathlib import Path
import sys
import tempfile
import traceback
import os

sys.dont_write_bytecode = True
CLI_ARGS = sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else []
sys.path.insert(0,str(Path(__file__).resolve().parent))
import build_match_moments as match
import bpy
from mathutils import Matrix, Quaternion, Vector

coach, offer, rally, room = match.coach, match.offer, match.rally, match.room
ART, FPS, FEET = match.ART, coach.FPS, offer.FEET
sys.path.insert(0,str(ART/"Equipment/scripts"))
from build_mop_kit import MOP_GRIP, MOP_TILT

REVIEW = coach.OUT/"review/CHAR-008"
CHECKS = REVIEW/"checks.json"
# STAFF-003 / ANIM-009: TidyBed (smoothing a treatment bed, 0.62 m) and TidyDesk (wiping a 0.75 m desk / café table).
# STAFF-004: TidyKitchen (wiping a 0.90 m staff kitchen worktop / hob).
# STAFF-005 / KI-125: TidyCounter (the barista wipes the 1.05 m café counter between guests, from the staff aisle).
KEYS = ("Mop", "DeskWork", "CafeServe", "PhysioTreat", "TidyBed", "TidyDesk", "TidyKitchen", "TidyCounter")
JOBS = dict(zip(KEYS,("Cleaner","Reception","Cafe","Physio","Physio","Cafe","Cafe","Cafe")))
DURATION = dict(zip(KEYS,(2.4,4.,4.,4.,4.,4.,4.,4.)))
LISTEN = "TT_Player_Listen"
LEFT_GRIP = .096
MOP_SWEEP_DEPTH = .788
MOP_SHAFT_TILT = math.radians(30.2)
KNEE_LIMIT = dict(Mop=35, DeskWork=25, CafeServe=25, PhysioTreat=25, TidyBed=25, TidyDesk=25, TidyKitchen=25, TidyCounter=25)
PELVIS_LIMIT = dict(Mop=.88, DeskWork=.93, CafeServe=.93, PhysioTreat=.93, TidyBed=.93, TidyDesk=.93, TidyKitchen=.93, TidyCounter=.93)
SPINE_LIMIT = dict(Mop=25, DeskWork=30, CafeServe=30, PhysioTreat=45, TidyBed=45, TidyDesk=35, TidyKitchen=30, TidyCounter=30)
CUP_PALM_DELTA = Vector((-.039,0,.053))
FURNITURE = {
    "DeskWork": ("Annex/export/ReceptionDesk.fbx","Wood",.75, (0,-.63,0), .190),
    # STAFF-004: the counter moved 1.30 m forward (staff aisle behind it); same contact shift (-0.156) as before.
    "CafeServe": ("RoomFurniture/export/CafeCounter.fbx","White",1.05, (0,.97,0), .185),
    "PhysioTreat": ("RoomFurniture/export/TreatmentBed.fbx","LoungeFabric",.62, (-.19,-.25,0), .165),
    "TidyBed": ("RoomFurniture/export/TreatmentBed.fbx","LoungeFabric",.62, (-.19,-.25,0), .165),
    "TidyDesk": ("Annex/export/ReceptionDesk.fbx","Wood",.75, (0,-.63,0), .190),
    # Turned round (flip): staff stand at the kitchen's front. Over the hob; same reach as TidyDesk (shift -0.048).
    "TidyKitchen": ("ClubItems/export/StaffKitchen.fbx","Wood",.90, (-.05,-.858,0), .190, True),
    # Where the barista serves (CafeServe's place and contact shift): wipes the counter top in front of them.
    "TidyCounter": ("RoomFurniture/export/CafeCounter.fbx","White",1.05, (0,.97,0), .185),
}
SHOTS = {
    "Mop": ((0,"centre"),(.28,"right"),(.60,"right edge"),(.92,"return"),
            (1.20,"centre"),(1.80,"left edge"),(2.40,"seam")),
    "DeskWork": ((0,"idle"),(.68,"reach"),(.96,"typing"),(1.42,"typing"),
                 (2.16,"looks up"),(2.44,"nod"),(3.00,"typing"),(4.0,"seam")),
    "CafeServe": ((0,"idle"),(.80,"wipe"),(1.28,"wipe"),(1.88,"grip"),
                  (2.24,"carry"),(2.68,"set down"),(3.00,"release"),(4.0,"seam")),
    "PhysioTreat": ((0,"idle"),(.76,"reach"),(1.08,"press"),(1.44,"knead"),
                    (1.96,"far press"),(2.48,"return"),(3.00,"release"),(4.0,"seam")),
    "TidyBed": ((0,"idle"),(.80,"reach"),(1.30,"smooth left"),(1.95,"smooth right"),
                (2.60,"smooth left"),(3.20,"release"),(4.0,"seam")),
    "TidyDesk": ((0,"idle"),(.80,"reach"),(1.30,"wipe left"),(1.95,"wipe right"),
                 (2.60,"wipe left"),(3.20,"release"),(4.0,"seam")),
    "TidyKitchen": ((0,"idle"),(.80,"reach"),(1.30,"wipe left"),(1.95,"wipe right"),
                    (2.60,"wipe left"),(3.20,"release"),(4.0,"seam")),
    "TidyCounter": ((0,"idle"),(.80,"reach"),(1.30,"wipe left"),(1.95,"wipe right"),
                    (2.60,"wipe left"),(3.20,"release"),(4.0,"seam")),
}


def local(x,y,z):
    return match.local((x,y,z))


def player(v):
    return [-v.x,v.z,-v.y]


def clip(key):
    return "TT_Staff_"+key


def fbx(key):
    return coach.fbx_path(clip(key))


def frame(t):
    return round(t*FPS)+1


def smooth(t,a,b):
    return rally.smooth((t-a)/(b-a))


def envelope(t,a,b,c,d):
    return smooth(t,a,b)*(1-smooth(t,c,d))


def measure(path,material,height_hint,previous_placement,distance,flip=False):
    """Get the broad horizontal work faces on the matching FBX material."""
    objects = import_objects(path,flip)
    planes = {}
    leading_edge = {}
    for obj in objects:
        if obj.type != "MESH":
            continue
        for face in obj.data.polygons:
            slot = obj.material_slots[face.material_index].material
            if material.lower() not in slot.name.lower():
                continue
            points = [obj.matrix_world @ obj.data.vertices[i].co for i in face.vertices]
            if max(p.z for p in points) - min(p.z for p in points) > 1e-5:
                continue
            z = round(points[0].z,5)
            if abs(z-height_hint)<.10:
                planes[z] = planes.get(z,0)+face.area
                leading_edge[z] = max(leading_edge.get(z,-math.inf), *(p.y for p in points))
    chosen = sorted(planes, key=lambda x:(round(planes[x],4), x), reverse=True)[0]
    assert abs(chosen-height_hint)<.025, (path, planes)
    edge = leading_edge[chosen]
    placement = Vector((previous_placement[0],-edge-distance,0))
    return dict(file=path, material=material, flip=flip, top_m=chosen, surface_area_m2=planes[chosen],
                placement_player_m=player(placement), root_to_edge_m=distance,
                surface_edge_before_placement_player_z_m=-edge,
                contact_depth_shift_m=previous_placement[1]-placement.y)


def import_objects(path,flip=False):
    old = set(bpy.context.scene.objects)
    bpy.ops.import_scene.fbx(filepath=str(ART/path),use_anim=False)
    new = list(set(bpy.context.scene.objects)-old)
    if flip: # STAFF-004: turned round about its origin, so its front faces the staff
        for obj in new:
            if obj.parent not in new:
                obj.matrix_world = Matrix.Rotation(math.pi,4,"Z") @ obj.matrix_world
        bpy.context.view_layer.update()
    return new


def heights():
    bpy.ops.wm.read_homefile(use_empty=True)
    data = {key:measure(*values) for key,values in FURNITURE.items()}
    for path in ("RoomFurniture/export/Cup.fbx",):
        objects = import_objects(path)
        coords = [obj.matrix_world@v.co for obj in objects if obj.type=="MESH" for v in obj.data.vertices]
        low,high = min(p.z for p in coords),max(p.z for p in coords)
        data["Cup"] = dict(file=path,bottom_relative_origin_m=low,height_m=high-low)
    return data


def mop_frame(t):
    # The pad rides flat on its angled socket. Changing stroke direction yaws the pad
    # while the shaft leans back toward the cleaner's hands.
    s = math.sin(2*math.pi*t/DURATION["Mop"])
    rotation = Matrix.Rotation(-s*.91-.26*(1-s*s),4,"Z") @ Matrix.Rotation(-MOP_SHAFT_TILT,4,"X")
    head = local(.35*s,.009,MOP_SWEEP_DEPTH-.147*s*s)
    rotation.translation = head + rotation.to_3x3()@Vector((0,0,MOP_GRIP))
    return head,rotation


def work_points(key,t,top,depth):
    if key=="DeskWork":
        points = {}
        for side,sign in (("l",-1),("r",1)):
            phase = t*2*math.pi*3.0 + sign*1.1
            points[side] = local(sign*(.125+.018*math.sin(phase*.5)),
                                 top+.008+.009*math.cos(phase),.35+depth)
        return points
    if key=="PhysioTreat":
        s = math.sin((t-.97)*2*math.pi/1.94)
        knead = math.sin(t*2*math.pi*2.35)
        return {
            "l":local(-.113+.087*s,top+.011+.007*knead,.35+.045*s+depth),
            "r":local(.113+.087*s,top+.011-.007*knead,.40+.045*s+depth),
        }
    if key.startswith("Tidy"):
        # Right palm sweeps side to side (1.3 s a stroke pair), the left rests flat beside it.
        s = math.sin((t-.95)*2*math.pi/1.3)
        return {"r":local(.11+.12*s,top+.011,.38+.03*math.cos((t-.95)*4*math.pi/1.3)+depth),
                "l":local(-.20,top+.011,.33+depth)}
    x = .055 + .125*math.sin((t-.64)*math.pi*3)
    return {"r":local(x,top+.011,.40+depth)}


def cup_path(t, surface, depth):
    first = local(.19,surface,.415+depth)
    last = local(.05,surface,.55+depth)
    u = smooth(t,1.88,2.68)
    return first.lerp(last,u)+Vector((0,0,.107*math.sin(math.pi*u)))


def axes(first, second):
    a=first.normalized()
    b=(second-a*second.dot(a)).normalized()
    return Matrix((a,b,a.cross(b))).transposed().to_quaternion()


class Motion:
    def __init__(self,rig,listen,furniture):
        self.rig,self.listen,self.furniture = rig,listen,furniture
        self.bases = offer.local_pose(rig,listen)
        self.anatomy = {s:rally.hand_anatomy(rig,s) for s in "lr"}
        self.palms = {s:a[4]*.67+a[2]*.020 for s,a in self.anatomy.items()}
        self.mop_attachment = None
        self.plants = {}
        # Ankle centres straddle the hips with a small stagger.
        for side in "lr":
            ankle,toe = ("foot_"+side,"ball_"+side)
            x,y,yaw_degrees = (.141,-.087,5) if side=="l" else (-.150,.045,-20)
            p = Vector((x,y,listen[ankle].translation.z))
            yaw = Matrix.Rotation(math.radians(yaw_degrees),4,"Z")
            bones = rig.data.bones
            for name in (ankle,toe):
                matrix = yaw @ bones[name].matrix_local
                matrix.translation = p + yaw.to_3x3()@(bones[name].head_local-bones[ankle].head_local)
                self.plants[name] = matrix
        _, opener = mop_frame(0)
        self.right_to_mop = opener.to_quaternion().inverted() @ self.mop_rotation("r",opener.to_3x3()@Vector((0,0,1)))

    def turn_body(self, pitch, shift, look, yaw=0, knee=16):
        rig = self.rig
        pelvis = rig.pose.bones["pelvis"]
        spin = room.rz(yaw)
        room.move_bone(rig,"pelvis",pelvis.head+Vector((shift[0],shift[1],0)),
                       spin@pelvis.matrix.to_quaternion())
        source = rally.snapshot(rig)
        # Set the pelvis from the leg reach itself. Leave room for soft knees
        # on the longer side, with the opposite foot holding its own plant.
        lift = []
        for side in "lr":
            h,k,f = (source[n+"_"+side].translation for n in ("thigh","calf","foot"))
            ankle = self.plants["foot_"+side].translation
            upper,lower = (k-h).length,(f-k).length
            span_squared = upper**2+lower**2+2*upper*lower*math.cos(math.radians(knee))
            offset = h-ankle
            vertical = math.sqrt(span_squared-offset.x**2-offset.y**2)
            lift.append(vertical-offset.z)
        room.move_bone(rig,"pelvis",pelvis.head+Vector((0,0,min(lift))),pelvis.matrix.to_quaternion())
        source = rally.snapshot(rig)
        for side,sign in (("l",1),("r",-1)):
            ankle,toe = ("foot_"+side,"ball_"+side)
            chain = ("thigh_"+side,"calf_"+side,ankle)
            target = self.plants[ankle]
            offer.aim_limb(rig,source,chain,target.translation,Vector((sign*.19,-1,0)))
            rally.set_rotation(rig,ankle,target.to_quaternion())
            point = rig.pose.bones[ankle].head+self.plants[toe].translation-target.translation
            room.move_bone(rig,toe,point,self.plants[toe].to_quaternion())

        # Hip hinge as one rigid rotation of the torso. Knees remain in the
        # planted leg solution, and only the neck and head add a look or nod.
        spine = rig.pose.bones["spine_01"]
        hinge = room.rx(pitch)
        room.move_bone(rig,spine.name,pelvis.head+hinge@(spine.head-pelvis.head),
                       hinge@spine.matrix.to_quaternion())
        head = rig.pose.bones["head"]
        rally.set_rotation(rig,head.name,room.rx(look)@head.matrix.to_quaternion())

    def shoulder_reach(self, side, drop, forward):
        rig = self.rig
        collar = rig.pose.bones["clavicle_"+side]
        shoulder = rig.pose.bones["upperarm_"+side]
        direction = shoulder.head-collar.head
        aimed = direction+Vector((0,-forward,-drop))
        rotation = direction.rotation_difference(aimed)
        rally.set_rotation(rig,collar.name,rotation@collar.matrix.to_quaternion())

    def standing(self):
        for bone in self.rig.pose.bones:
            bone.matrix_basis = self.bases[bone.name]
        rally.update()

    def hand(self,side,target,rot,weight=1,lift=0,curl=None,curl_weight=None):
        rig = self.rig
        b = rig.pose.bones["hand_"+side]
        q = b.matrix.to_quaternion()
        palm = self.palms[side]
        orient = q.slerp(rot,weight)
        goal = (b.matrix@palm).lerp(target,weight)+Vector((0,0,lift))-orient@palm
        pose = rally.snapshot(rig)
        chain = ("upperarm_"+side,"lowerarm_"+side,b.name)
        sign = 1 if side=="l" else -1
        pole = rally.reference_pole(pose,*chain).lerp(Vector((sign*.65,.35,-.65)),weight)
        offer.aim_limb(rig,pose,chain,goal,pole)
        rally.set_rotation(rig,b.name,orient)
        blend = weight if curl_weight is None else curl_weight
        if curl and blend:
            current = {n:rig.pose.bones[n].matrix_basis.copy() for n in self.bases
                       if n.endswith("_"+side) and n.startswith(tuple(room.DIGITS))}
            coach.bend_fingers(rig,side,curl)
            for n,basis in current.items():
                rig.pose.bones[n].matrix_basis = basis.lerp(rig.pose.bones[n].matrix_basis,blend)
            rally.update()

    def palm_down(self,side,heading=0):
        finger,_,normal,*_ = self.anatomy[side]
        return axes(Vector((heading,-1.,-.08)),Vector((0,0,-1)))@axes(finger,normal).inverted()

    def mop_rotation(self,side,shaft):
        _,across,*_ = self.anatomy[side]
        neutral = self.listen["hand_"+side].to_quaternion()
        direction = neutral@across
        # Set the thumb side along the handle with the shortest turn from the
        # relaxed wrist. Both hand rolls use a fixed sign across the stroke.
        turned = (-direction).rotation_difference(shaft)@neutral
        return Quaternion(shaft,math.radians(-18 if side=="r" else 16))@turned

    def pose(self,key,f):
        t = (f-1)/FPS
        self.standing()
        if key=="Mop":
            _,mop = mop_frame(t)
            p = mop.translation
            shaft = mop.to_3x3()@Vector((0,0,1))
            s = math.sin(2*math.pi*t/2.4)
            self.turn_body(6+5*s*s,(.36*p.x,-.029-.034*s*s),4,yaw=10-4*s,knee=20)
            for side in "rl":
                self.shoulder_reach(side,.047,.045)
            grip = dict(index=(31,62,81),middle=(35,70,92),ring=(39,77,97),
                        pinky=(42,81,104),thumb=(18,36,49))
            for side in "rl":
                target = p-shaft*(LEFT_GRIP if side=="l" else 0)
                rot = mop.to_quaternion()@self.right_to_mop if side=="r" else self.mop_rotation(side,shaft)
                self.hand(side,target,rot,curl=grip)
            if self.mop_attachment is None:
                hand = self.rig.pose.bones["hand_r"].matrix
                self.mop_attachment = hand.inverted()@mop
            return
        top = self.furniture[key]["top_m"]
        depth = self.furniture[key]["contact_depth_shift_m"]
        points = work_points(key,t,top,depth)
        if key=="DeskWork":
            a = envelope(t,.09,.82,3.10,3.88)
            nod = 13*envelope(t,2.24,2.42,2.45,2.64)
            look = 15*a-18*envelope(t,1.63,2.12,2.65,2.98)+nod
            self.turn_body(17*a,(0,-.014*a),look-7*a,knee=16+4*a)
            for side,target in points.items():
                self.shoulder_reach(side,.023*a,.012*a)
                self.hand(side,target,self.palm_down(side),a,
                          lift=.048*math.sin(math.pi*a),curl=coach.OPEN)
        elif key=="CafeServe":
            a = envelope(t,.10,.65,1.34,1.66)
            b = envelope(t,1.37,1.88,2.72,3.62)
            w = max(a,b)
            self.turn_body(7*w,(-.008*w,-.014*w),10*w)
            cup = cup_path(t,top,depth)
            target = points["r"].lerp(cup+CUP_PALM_DELTA,b/max(a+b,1e-8))
            transition = smooth(t,1.35,1.88)
            f,n = self.anatomy["r"][0],self.anatomy["r"][2]
            hold = axes(Vector((-.33,-1,-.05)),Vector((1,-.3,0)))@axes(f,n).inverted()
            grasp = envelope(t,1.66,1.88,2.68,2.92)
            grip = dict(index=(21,48,67),middle=(26,54,76),ring=(29,59,80),
                        pinky=(32,62,86),thumb=(18,34,48))
            self.hand("r",target,self.palm_down("r").slerp(hold,transition),w,
                      curl=grip,curl_weight=grasp,lift=.13*envelope(t,.15,.36,.48,.65)+.10*envelope(t,2.72,2.88,3.16,3.62))
        elif key.startswith("Tidy"):
            a = envelope(t,.15,.90,3.05,3.85)
            bed = key=="TidyBed"
            sway = math.sin((t-.95)*2*math.pi/1.3)*a
            self.turn_body((38.5 if bed else 12 if key=="TidyKitchen" else 6 if key=="TidyCounter" else 22)*a,(.010*sway,(.093 if bed else .03)*a),-10*a,yaw=3*sway,knee=16-2.5*a)
            for side,target in points.items():
                self.shoulder_reach(side,(.093 if bed else .04)*a,.027*a)
                self.hand(side,target,self.palm_down(side, .12 if side=="l" else -.12),a,
                          lift=.065*math.sin(math.pi*a),curl=coach.OPEN)
        else:
            a = envelope(t,.15,.90,3.05,3.85)
            lean = .012*math.sin((t-.95)*2*math.pi/1.94)*a
            self.turn_body(38.5*a,(lean,.093*a),-10*a,yaw=2*lean/.012,knee=16-2.5*a)
            for side,target in points.items():
                self.shoulder_reach(side,.093*a,.027*a)
                self.hand(side,target,self.palm_down(side, .12 if side=="l" else -.12),a,
                          lift=.065*math.sin(math.pi*a),curl=coach.OPEN)


def neutral():
    authored = offer.author_first("CoachAnims.blend",(LISTEN,))[LISTEN]
    return offer.import_motion(LISTEN,authored,1)[0][0]


def hashes():
    clip_paths = {fbx(k) for k in KEYS}
    return {p.relative_to(ART).as_posix():hashlib.sha256(p.read_bytes()).hexdigest()
            for p in sorted(ART.glob("**/export/**/*")) if p.is_file()
            and p not in clip_paths}


def posture_metrics(poses,listen):
    max_knee = max_spine = max_width = max_stagger = support_offset = 0.
    min_pelvis = math.inf
    for pose in poses:
        pelvis = pose["pelvis"].translation
        root = pose["Root"].translation
        spine = pose["neck_01"].translation-pelvis
        max_spine = max(max_spine,math.degrees(spine.angle(Vector((0,0,1)))))
        min_pelvis = min(min_pelvis,(pelvis.z-root.z)/listen["pelvis"].translation.z)
        feet = [pose["foot_"+side].translation for side in "lr"]
        max_width = max(max_width,abs(feet[0].x-feet[1].x))
        max_stagger = max(max_stagger,abs(feet[0].y-feet[1].y))
        support_offset = max(support_offset,(pelvis.xy-(feet[0]+feet[1]).xy/2).length)
        for side in "lr":
            h,k,f = [pose[n+"_"+side].translation for n in ("thigh","calf","foot")]
            max_knee = max(max_knee,math.degrees((k-h).angle(f-k)))
    return dict(max_knee_flex_deg=max_knee,min_pelvis_ratio=min_pelvis,
                max_spine_tilt_deg=max_spine,foot_spacing_m=dict(
                    sideways=max_width,front_to_back=max_stagger),
                max_pelvis_to_ankle_midpoint_m=support_offset)


def verify(furniture,listen,before):
    rig,_ = coach.load_member()
    reference = coach.hierarchy(rig)
    motion = Motion(rig,listen,furniture)
    motion.standing()
    motion.turn_body(0,(0,0),0)
    standing = coach.world_pose(rig)
    openings = {}
    for key in KEYS:
        motion.pose(key,1)
        openings[key] = coach.world_pose(rig)
    attachment = motion.mop_attachment
    palms = motion.palms
    after = hashes()
    report = dict(furniture=furniture, clips={}, failed_limits=[],
                  existing_exports_sha256=dict(before=before,after=after,identical=before==after))
    if before!=after:
        report["failed_limits"].append("existing export SHA-256")
    cafe = furniture["CafeServe"]
    report["cup_staging"] = dict(pickup_s=1.88, set_down_s=2.68, release_end_s=2.92,
        pickup_base_player_m=player(cup_path(1.88,cafe["top_m"],cafe["contact_depth_shift_m"])),
        set_down_base_player_m=player(cup_path(2.68,cafe["top_m"],cafe["contact_depth_shift_m"])),
        base_to_right_palm_player_m=player(CUP_PALM_DELTA))
    report["mop_attachment"] = dict(bone="RightHand (hand_r)", offset_bone_local_m=list(attachment.translation),
        rotation_bone_local_quaternion_xyzw=[attachment.to_quaternion()[i] for i in (1,2,3,0)],
        coordinates="Member_A Blender hand_r local to mop Blender object local; convert bone basis on Unity Humanoid import",
        local_mop_positive_y_after_fbx_export="shaft towards handle cap",
        right_grip_player_m=player(mop_frame(0)[1].translation),
        grip_quaternion_blender_object_xyzw=[mop_frame(0)[1].to_quaternion()[i] for i in (1,2,3,0)],
        right_and_left_grip_along_shaft_from_right_m=[0,-LEFT_GRIP],
        mop_head_centre_offset_from_right_along_shaft_m=-MOP_GRIP,
        sample_interval_s=1/(FPS*offer.SUBSTEPS))
    for key in KEYS:
        frames = frame(DURATION[key])
        poses,info = offer.import_motion(clip(key),openings[key],(frames-1)*offer.SUBSTEPS+1)
        hierarchy = info.pop("hierarchy")
        seam = rally.difference(poses[0],poses[-1])["rotation_deg"]
        opening_by_bone = {n:rally.angle(m.to_quaternion(),listen[n].to_quaternion()) for n,m in poses[0].items()}
        start = max(opening_by_bone.values())
        foot = max(rally.foot_diameter([p[n].translation for p in poses]) for n in FEET)
        root = rally.foot_diameter([p["Root"].translation for p in poses])
        neutral_delta = max(rally.difference(p,standing)["rotation_deg"] for p in (poses[0],poses[-1]))
        metrics = posture_metrics(poses,listen)
        contacts = []
        left_gap = max_right_gap = 0.
        pad_z, shaft_elevation = [], []
        for i,pose in enumerate(poses):
            t = i/(FPS*offer.SUBSTEPS)
            hands = {s:pose["hand_"+s]@palms[s] for s in "lr"}

            def record(name,expected,position):
                contacts.append(dict(name=name,time_s=round(t,3),target_player_m=player(expected),
                                     actual_player_m=player(position),error_m=(position-expected).length))

            if key=="Mop":
                head,expected = mop_frame(t)
                mop = pose["hand_r"]@attachment
                shaft = mop.to_3x3()@Vector((0,0,1))
                centre = mop@Vector((0,0,-MOP_GRIP))
                shaft_elevation.append(math.degrees(math.asin(min(1.,abs(shaft.normalized().z)))))
                pad = mop.to_3x3()@Matrix.Rotation(MOP_TILT,3,"X")
                pad_z.extend((centre+pad@Vector((x,y,0))).z
                             for x in (-.193,.193) for y in (-.0555,.0555))
                record("mop pad underside centre",head,centre)
                record("right grip",expected.translation,hands["r"])
                record("left grip",expected.translation-expected.to_3x3()@Vector((0,0,LEFT_GRIP)),hands["l"])
                left_gap=max(left_gap,(hands["l"]-mop.translation).cross(shaft).length)
                max_right_gap=max(max_right_gap,(hands["r"]-mop.translation).length)
            else:
                top=furniture[key]["top_m"]
                depth=furniture[key]["contact_depth_shift_m"]
                if key=="DeskWork" and .82<=t<=3.10:
                    for side,target in work_points(key,t,top,depth).items():
                        record("typing palm "+side,Vector((target.x,target.y,top)),hands[side])
                if key=="PhysioTreat" and .90<=t<=3.05:
                    for side,target in work_points(key,t,top,depth).items():
                        record("treatment palm "+side,Vector((target.x,target.y,top)),hands[side])
                if key.startswith("Tidy") and .90<=t<=3.05:
                    for side,target in work_points(key,t,top,depth).items():
                        record("tidy palm "+side,Vector((target.x,target.y,top)),hands[side])
                if key=="CafeServe" and .65<=t<=1.34:
                    target=work_points(key,t,top,depth)["r"]
                    record("wipe palm",Vector((target.x,target.y,top)),hands["r"])
                if key=="CafeServe" and t==2.68:
                    record("cup base at release",cup_path(2.68,top,depth),hands["r"]-CUP_PALM_DELTA)
        err=max(row["error_m"] for row in contacts)
        valid_fbx = hierarchy==reference and info["fps"]==FPS and info["frames"]==frames and info["action_count"]==1
        spacing = metrics["foot_spacing_m"]
        limits = {"FBX":valid_fbx,"loop seam":seam<2,"foot slide":foot<.01,
                  "root drift":root<.0001,"exact points":err<=.02,
                  "front-to-back spacing":spacing["front_to_back"]<=.30,
                  "sideways spacing":spacing["sideways"]<=.45,
                  "knee flexion":metrics["max_knee_flex_deg"]<=KNEE_LIMIT[key],
                  "pelvis height":metrics["min_pelvis_ratio"]>=PELVIS_LIMIT[key],
                  "spine tilt":metrics["max_spine_tilt_deg"]<=SPINE_LIMIT[key]}
        if key!="Mop":
            limits["neutral opening and closing"] = max(start,rally.difference(poses[-1],listen)["rotation_deg"])<=15
        if key=="Mop":
            floor = [row["actual_player_m"][1] for row in contacts if row["name"]=="mop pad underside centre"]
            limits["mop floor"]=max(pad_z)<=.02 and min(pad_z)>=-.003
            limits["left hand handle gap"]=left_gap<=.02
            limits["mop shaft elevation"]=min(shaft_elevation)>=50 and max(shaft_elevation)<=60
            head_rows = [r["actual_player_m"] for r in contacts if r["name"]=="mop pad underside centre"]
            limits["mop arc"]=min(p[2] for p in head_rows)>=.60 and max(p[2] for p in head_rows)<=.80
            limits["mop sweep"]=abs(min(p[0] for p in head_rows)+.35)<=.02 and abs(max(p[0] for p in head_rows)-.35)<=.02
        else:
            floor=[]
        report["failed_limits"].extend(f"{clip(key)}: {name}" for name,passed in limits.items() if not passed)
        report["clips"][clip(key)] = dict(length_s=(frames-1)/FPS,frames=frames,loop_seam_deg=seam,
            max_foot_slide_m=foot,root_drift_m=root,start_max_deg=start,
            start_max_vs_staff_stance_deg=neutral_delta,max_exact_point_error_m=err,
            root_to_edge_m=MOP_SWEEP_DEPTH if key=="Mop" else furniture[key]["root_to_edge_m"],
            root_to_edge_reference="nominal centre-stroke pad depth" if key=="Mop" else "near edge of horizontal work surface",
            neutral_reference=LISTEN,
            **metrics,
            start_max_bone=max(opening_by_bone,key=opening_by_bone.get),
            opening_bone_delta_deg=opening_by_bone,exact_points=contacts,limits=limits,fbx=dict(info,hierarchy_matches=hierarchy==reference,bytes=fbx(key).stat().st_size))
        if floor:
            report["clips"][clip(key)].update(mop_min_max_floor_m=[min(floor),max(floor)],
                mop_pad_sole_min_max_floor_m=[min(pad_z),max(pad_z)],
                left_hand_max_gap_m=left_gap,right_hand_max_gap_m=max_right_gap,
                shaft_elevation_range_deg=[min(shaft_elevation),max(shaft_elevation)],
                mop_work_grip_opening_accepted_in_review=True)
    CHECKS.write_text(json.dumps(report,indent=2)+"\n")
    for name,row in report["clips"].items():
        print(name,{k:row[k] for k in ("start_max_deg","max_knee_flex_deg","min_pelvis_ratio","max_spine_tilt_deg","max_exact_point_error_m")},flush=True)
    print("failed_limits",report["failed_limits"],flush=True)
    return report


def add_furniture(station):
    offset = match.local(station["placement_player_m"])
    objects = import_objects(station["file"],station.get("flip",False))
    imported = set(objects)
    for obj in objects:
        if obj.parent not in imported:
            obj.location += Vector(offset)


def render_all(furniture,listen,keys):
    sys.path.insert(0,str(ART/"Characters/scripts"))
    from render_workwear import append_character, plane
    from review_hall_staff import tint
    from render_sportswear import setup

    rig,_ = coach.load_member()
    controller = Motion(rig,listen,furniture)
    openings = {}
    for key in KEYS:
        controller.pose(key,1)
        openings[key] = coach.world_pose(rig)
    attachment = controller.mop_attachment.copy()

    for key in keys:
        times = {frame(t):t for t,_ in SHOTS[key]}
        notes = {frame(t):label for t,label in SHOTS[key]}
        # import_motion samples at four times the frame cadence.
        samples,_ = offer.import_motion(clip(key),openings[key],(frame(DURATION[key])-1)*offer.SUBSTEPS+1)
        rig,mesh = coach.load_member()
        job_name = "Staff_"+JOBS[key]
        job_rig,job_mesh = append_character(job_name)
        with tempfile.TemporaryDirectory(prefix="staff-tint-",dir=REVIEW) as scratch:
            tint(job_mesh,job_name,Path(scratch))
            next(n.image for n in job_mesh.data.materials[0].node_tree.nodes if n.type=="TEX_IMAGE").pack()
        # Fit the job mesh to the measured pose for this review row. Rest-axis
        # corrections retain the native bone rolls when the skins share a pose.
        corrections = {b.name:rig.data.bones[b.name].matrix_local.to_quaternion().inverted()
                       @ b.matrix_local.to_quaternion() for b in job_rig.data.bones}
        inv_job = job_rig.matrix_world.inverted()
        mop = cup = None
        if key=="Mop":
            mop = match.append_prop("Mop","Mop")
            bucket = match.append_prop("MopBucket","MopBucket")
            bucket.location = (.56,.13,0)
        else:
            add_furniture(furniture[key])
            if key=="CafeServe":
                cup = next(obj for obj in import_objects("RoomFurniture/export/Cup.fbx") if obj.type=="MESH")
        plane()
        sc,camera = setup()
        sc.render.resolution_x,sc.render.resolution_y = 388,345
        sc.cycles.samples = 6
        target = (0,-.36,.79)
        views = {"front":((2.3,-4.9,2.1),target,2.22),
                 "side":((4.8,-.4,1.9),target,2.19)}
        if key=="DeskWork":
            views["front"] = ((-1.9,-4.4,3.8),(.04,-.40,.73),2.58)
            views["side"] = ((-4.8,-.14,2.1),(.04,-.27,.79),2.25)
        if key in ("CafeServe","TidyCounter"):
            views["front"] = ((-2.0,-4.8,2.62),(-.10,-.50,.86),2.38)
            views["side"] = ((-4.9,-.05,2.22),(0,-.40,.86),2.24)
        if key in ("PhysioTreat","TidyBed"):
            views["front"] = ((2.42,-4.8,2.52),(-.17,-.41,.76),2.33)
        if key=="TidyKitchen": # STAFF-004: from behind the worker (the kitchen's front), the fridge end is on the left
            views["front"] = ((-2.3,3.4,2.5),(0,-.30,.95),2.4)
            views["side"] = ((4.6,.6,1.9),(0,-.30,.95),2.3)
        elif key=="TidyDesk":
            views["front"] = ((-1.9,-4.4,3.8),(.04,-.40,.73),2.58)
            views["side"] = ((-4.8,-.14,2.1),(.04,-.27,.79),2.25)

        views[job_name] = views["side"] if key=="DeskWork" else views["front"]

        def stage(view,f):
            pose = samples[(f-1)*offer.SUBSTEPS]
            job_row = view==job_name
            mesh.hide_render = job_row
            job_mesh.hide_render = not job_row
            if job_row:
                fitted = {}
                for n,matrix in pose.items():
                    bone = (matrix.to_quaternion()@corrections[n]).to_matrix().to_4x4()
                    bone.translation = matrix.translation
                    fitted[n] = inv_job@bone
                offer.apply_pose(job_rig,fitted)
            else:
                offer.apply_pose(rig,pose)
            if mop:
                mop.matrix_world = pose["hand_r"]@attachment
            if cup:
                top = furniture[key]["top_m"]
                t = times[f]
                bottom = cup_path(t,top,furniture[key]["contact_depth_shift_m"])
                if 1.88<=t<=2.68:
                    bottom = pose["hand_r"]@controller.palms["r"]-CUP_PALM_DELTA
                cup.location = bottom-Vector((0,0,furniture["Cup"]["bottom_relative_origin_m"]))
            rally.camera_view(camera,*views[view])
            rally.update()

        rally.sheet(REVIEW,clip(key),list(times),list(views),stage,notes)

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--check",action="store_true")
    parser.add_argument("--render",action="store_true")
    parser.add_argument("--clip",choices=KEYS,help="Build or render one clip")
    args = parser.parse_args(CLI_ARGS)
    REVIEW.mkdir(exist_ok=True,parents=True)
    before = hashes()
    if (args.check or args.render) and CHECKS.exists():
        before = json.loads(CHECKS.read_text())["existing_exports_sha256"]["before"]
    furniture = heights()
    listen = neutral()
    if not (args.check or args.render):
        rig,_ = coach.load_member()
        motion = Motion(rig,listen,furniture)
        bpy.context.scene.render.fps = FPS
        for key in (args.clip,) if args.clip else KEYS:
            frames = frame(DURATION[key])
            action = rally.make_action(rig,clip(key),frames,True,lambda f:motion.pose(key,f))
            rally.export(rig,action,frames)
    report = verify(furniture,listen,before)
    if args.render:
        render_all(furniture,listen,(args.clip,) if args.clip else KEYS)
    return 2 if report["failed_limits"] else 0


if __name__ == "__main__":
    try:
        code = main()
    except Exception:
        traceback.print_exc()
        code = 1
    sys.stdout.flush()
    sys.stderr.flush()
    os._exit(code)
