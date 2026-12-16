"""Build ANIM-007 headless. Pass -- --render or -- --check to review the exported FBX."""
import argparse
import hashlib
import json
import math
from pathlib import Path
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import build_coach_anims as coach

import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

rally, room = coach.rally, coach.room
NAME = "TT_Player_OfferRacket"
READY = "TT_Ready_Idle"
LISTEN = "TT_Player_Listen"
ADJUST = "TT_Coach_AdjustRacket"
DRIVE = "TT_Rally_Drive"
LENGTH = 2.6
FPS = coach.FPS
FRAMES = coach.frame(LENGTH)
SUBSTEPS = 4
REVIEW = coach.OUT / "review/ANIM-007"
TARGET = Vector((-.25, -.42, .95))
# The game retains the incoming heading. Use a straight-on approach in review.
TURN = Matrix.Rotation(math.pi, 4, 'Z')
SPOT = TARGET - TURN.to_3x3() @ coach.ADJUST
SPOT.z = 0
PLACEMENT = Matrix.Translation(SPOT) @ TURN
FEET = ("foot_l", "ball_l", "foot_r", "ball_r")
STANCE_BLEND = .62
AXIS = Vector((.283, .074, -.956)).normalized()
FACE = Vector((.278, -.045, .079))


def hashes():
    return {path.name: hashlib.sha256(path.read_bytes()).hexdigest()
            for path in sorted(coach.EXPORT.iterdir()) if path.is_file() and path != coach.fbx_path(NAME)}


def author_first(file, names):
    bpy.ops.wm.open_mainfile(filepath=str(coach.OUT / file))
    rig = bpy.data.objects["Member_A"]
    scene = bpy.context.scene
    result = {}
    for name in names:
        action = bpy.data.actions[name]
        rally.assign(rig, action)
        scene.frame_set(round(action.frame_range[0]))
        result[name] = coach.world_pose(rig)
    return result


def import_motion(name, first_pose, sample_count):
    scene, rig, action, first, last = coach.import_export(coach.fbx_path(name))
    scene.frame_set(first)
    initial = coach.world_pose(rig)
    # The FBX rest pose is its opening pose, with FBX-specific bone axes. Use
    # the source opening orientations to map those axes back to Member_A.
    alignment = {n: m.to_quaternion().inverted() @ first_pose[n].to_quaternion()
                 for n, m in initial.items()}
    poses = []
    for i in range(sample_count):
        coach.sample_frame(scene, first + i / SUBSTEPS)
        pose = {}
        for n, m in coach.world_pose(rig).items():
            mapped = (m.to_quaternion() @ alignment[n]).to_matrix().to_4x4()
            mapped.translation = m.translation
            pose[n] = mapped
        poses.append(pose)
    return poses, dict(fps=rally.fbx_header_fps(coach.fbx_path(name)), action=action.name,
                       action_count=len(bpy.data.actions), frames=last-first+1,
                       bones=len(rig.data.bones), hierarchy=coach.hierarchy(rig), mesh_count=0)


def apply_pose(rig, pose):
    for bone in rig.pose.bones:
        bind = bone.bone.matrix_local
        if bone.parent:
            bone.matrix_basis = bone.bone.convert_local_to_pose(
                pose[bone.name], bind, parent_matrix=pose[bone.parent.name],
                parent_matrix_local=bone.parent.bone.matrix_local, invert=True)
        else:
            bone.matrix_basis = bone.bone.convert_local_to_pose(pose[bone.name], bind, invert=True)
    rally.update()


def local_pose(rig, pose):
    apply_pose(rig, pose)
    return {b.name: b.matrix_basis.copy() for b in rig.pose.bones}


def aim_limb(rig, source, chain, target, pole):
    """Aim along each actual joint offset, including legacy Ready translations."""
    upper, lower, _ = chain
    shoulder, elbow, end = (source[n].translation for n in chain)
    a, b = elbow - shoulder, end - elbow
    length_a, length_b = a.length, b.length
    reach = target - shoulder
    direction = reach.normalized()
    span = min(length_a + length_b - .0001, max(abs(length_a - length_b) + .0001, reach.length))
    along = (span**2 + length_a**2 - length_b**2) / (2 * span)
    bend = (pole - direction * direction.dot(pole)).normalized()
    arm = direction * along + bend * math.sqrt(max(0, length_a**2 - along**2))
    forearm = direction * span - arm
    for name, old, new in ((upper, a, arm), (lower, b, forearm)):
        delta = old.normalized().rotation_difference(new.normalized())
        rally.set_rotation(rig, name, delta @ source[name].to_quaternion())


class Offer:
    def __init__(self, rig, ready, listen):
        self.rig, self.ready, self.listen = rig, ready, listen
        self.grip = rally.bat_grip(rig)
        self.ready_local = local_pose(rig, ready)
        self.listen_local = local_pose(rig, listen)
        self.grip_fingers = self.make_grip()
        self.plants = {n: ready[n].lerp(listen[n], STANCE_BLEND) for n in FEET}
        self.poles = [{s: rally.reference_pole(p, f"thigh_{s}", f"calf_{s}", f"foot_{s}")
                       for s in ("l", "r")} for p in (ready, listen)]

    def make_grip(self):
        """Close the four fingers around the handle in its local frame."""
        rig = self.rig
        apply_pose(rig, self.ready)
        bat = rally.held_bat(rig, self.grip)
        inverse = bat.inverted()
        targets = ((-.016, .005), (-.012, -.018), (.010, -.016))
        pose = {f"thumb_0{i}_r": self.ready_local[f"thumb_0{i}_r"] for i in range(1, 4)}
        for digit in ("index", "middle", "ring", "pinky"):
            for i, (x, y) in enumerate(targets, 1):
                name = f"{digit}_0{i}_r"
                bone = rig.pose.bones[name]
                tip = rig.pose.bones[f"{digit}_0{i+1}_r"].head if i < 3 else bone.tail
                z = max(-.064, min(-.017, (inverse @ bone.head).z))
                destination = bat @ Vector((x, y, z))
                turn = (tip - bone.head).normalized().rotation_difference((destination - bone.head).normalized())
                rally.set_rotation(rig, name, Quaternion().slerp(turn, .90) @ bone.matrix.to_quaternion())
                pose[name] = bone.matrix_basis.copy()
        return pose

    def pose(self, frame):
        t = (frame - 1) / FPS
        approach = rally.smooth(t / .60)
        retract = rally.smooth((t - 2.2) / .4)
        present = approach * (1 - retract)
        relax = .60 * approach + .40 * retract
        self.settle(relax, present)
        self.wrist(t, present)

    def settle(self, relax, present):
        rig = self.rig
        # Plant both shoes between the reference stances so the transition can
        # straighten the knees while keeping the foot positions fixed.
        for b in rig.pose.bones:
            n = b.name
            basis = self.ready_local[n].lerp(self.listen_local[n], relax)
            if n in self.grip_fingers:
                basis = basis.lerp(self.grip_fingers[n], present)
            b.matrix_basis = basis
        rig.pose.bones["Root"].matrix_basis = self.ready_local["Root"]
        rally.update()

        pelvis = rig.pose.bones["pelvis"]
        hip = pelvis.head.copy() - Vector((0, 0, .012 * relax))
        room.move_bone(rig, "pelvis", hip, pelvis.matrix.to_quaternion())
        ref = rally.snapshot(rig)
        for s in ("l", "r"):
            foot = f"foot_{s}"
            pole = self.poles[0][s].lerp(self.poles[1][s], relax)
            aim_limb(rig, ref, (f"thigh_{s}", f"calf_{s}", foot), self.plants[foot].translation, pole)
            rally.set_rotation(rig, foot, self.plants[foot].to_quaternion())
            toe = f"ball_{s}"
            room.move_bone(rig, toe, self.plants[toe].translation, self.plants[toe].to_quaternion())

        spine = rig.pose.bones["spine_01"]
        rally.set_rotation(rig, spine.name, room.rx(8 * present) @ spine.matrix.to_quaternion())

        # Add blade tracking to the blended head and neck, with most of the
        # tilt carried by the head.
        neck, head = (rig.pose.bones[n] for n in ("neck_01", "head"))
        head_q = head.matrix.to_quaternion()
        facing = head_q @ self.ready["head"].to_quaternion().inverted() @ coach.FRONT
        aim = (TARGET - head.head).normalized()
        look = facing.rotation_difference(aim)
        for bone, fraction in ((neck, .25), (head, .73)):
            source = head_q if bone == head else bone.matrix.to_quaternion()
            rotation = Quaternion().slerp(look, present * fraction)
            rally.set_rotation(rig, bone.name, rotation @ source)

    def wrist(self, t, present):
        if not present:
            return
        rig = self.rig
        hand = rig.pose.bones["hand_r"]
        # The handle points down toward the blade, so negative twist about it
        # follows the coach's positive world-up turn.
        roll = Quaternion(AXIS, -math.radians(coach.adjust_turn(t)))
        bat = rally.axes(AXIS, roll @ FACE)
        bat.translation = TARGET - bat.to_3x3() @ rally.BAT_CENTRE
        target = bat @ self.grip.inverted()
        wrist = hand.head.lerp(target.translation, present)
        rotation = hand.matrix.to_quaternion().slerp(target.to_quaternion(), present)

        before = rally.snapshot(rig)
        pole = rally.reference_pole(before, "upperarm_r", "lowerarm_r", "hand_r")
        aim_limb(rig, before, ("upperarm_r", "lowerarm_r", "hand_r"), wrist,
                 pole.lerp(Vector((-.82, .25, -.78)), present))
        fore = rig.pose.bones["lowerarm_r"]
        line = (hand.head - fore.head).normalized()
        twist = coach.twist_angle(rotation @ hand.matrix.to_quaternion().inverted(), line)
        twist = (twist + math.pi) % math.tau - math.pi
        rally.set_rotation(rig, fore.name, Quaternion(line, .55 * twist) @ fore.matrix.to_quaternion())
        rally.set_rotation(rig, hand.name, rotation)


def mesh_surface(mesh):
    dep = bpy.context.evaluated_depsgraph_get()
    obj = mesh.evaluated_get(dep)
    data = obj.data
    data.calc_loop_triangles()
    vertices = np.empty((len(data.vertices), 3), dtype=np.float32)
    data.vertices.foreach_get("co", vertices.ravel())
    world = np.asarray(obj.matrix_world)
    vertices = vertices @ world[:3, :3].T + world[:3, 3]
    triangles = np.empty((len(data.loop_triangles), 3), dtype=np.int32)
    data.loop_triangles.foreach_get("vertices", triangles.ravel())
    return vertices, triangles


def tree_for(surface):
    return BVHTree.FromPolygons(*surface, all_triangles=True)


def surface_gap(a, b, upper_bound):
    """Minimum triangle-surface distance from vertex/face and edge/edge pairs."""
    trees = [tree_for(surface) for surface in (a, b)]
    overlap = trees[0].overlap(trees[1])
    if overlap:
        return 0., len(overlap)
    distance = upper_bound
    for (vertices, _), (other, _), tree in ((a, b, trees[1]), (b, a, trees[0])):
        low, high = other.min(axis=0) - distance, other.max(axis=0) + distance
        near = vertices[((vertices >= low) & (vertices <= high)).all(axis=1)]
        for vertex in near:
            gap = tree.find_nearest(vertex, distance)[3]
            if gap is not None:
                distance = min(distance, gap)
    # Once vertex/face distances give an upper bound, discard triangles
    # outside the other mesh's bounds expanded by that distance.
    edges = []
    for (vertices, triangles), (other, _), tree in ((a, b, trees[1]), (b, a, trees[0])):
        corners = vertices[triangles]
        low, high = other.min(axis=0) - distance, other.max(axis=0) + distance
        mask = ((corners.max(axis=1) >= low) & (corners.min(axis=1) <= high)).all(axis=1)
        selected = triangles[mask]
        ids = np.concatenate((selected[:, (0, 1)], selected[:, (1, 2)], selected[:, (0, 2)]))
        segments = vertices[np.unique(np.sort(ids, axis=1), axis=0)]
        radii = np.linalg.norm(segments[:, 1] - segments[:, 0], axis=1) * .5
        near = [tree.find_nearest(mid, distance + radius + 1e-6)[3] is not None
                for mid, radius in zip(segments.mean(axis=1), radii)]
        edges.append(segments[np.asarray(near, dtype=bool)])
    av, bv = edges
    if not len(av) or not len(bv):
        return distance, 0
    mids_a, mids_b = av.mean(axis=1), bv.mean(axis=1)
    ra, rb = (np.linalg.norm(v[:, 1] - v[:, 0], axis=1) * .5 for v in (av, bv))
    lookup = KDTree(len(bv))
    for j, middle in enumerate(mids_b):
        lookup.insert(middle, j)
    lookup.balance()
    max_radius = float(rb.max())
    left, right = [], []
    for i, middle in enumerate(mids_a):
        for _, j, separation in lookup.find_range(middle, distance + ra[i] + max_radius):
            if separation < distance + ra[i] + rb[j]:
                left.append(i)
                right.append(j)
    if left:
        # The unconstrained closest points only add candidates in both segment
        # interiors. Boundary cases are covered by the vertex/face checks.
        p, q = av[left].astype(np.float64), bv[right].astype(np.float64)
        u, v, w = p[:, 1] - p[:, 0], q[:, 1] - q[:, 0], p[:, 0] - q[:, 0]
        uu, uv, vv, uw, vw = ((x * y).sum(axis=1) for x, y in ((u,u),(u,v),(v,v),(u,w),(v,w)))
        denominator = uu * vv - uv * uv
        valid = denominator > 1e-20
        s = np.divide(uv * vw - vv * uw, denominator, where=valid, out=np.zeros_like(uu))
        t = np.divide(uu * vw - uv * uw, denominator, where=valid, out=np.zeros_like(uu))
        inside = valid & (s > 0) & (s < 1) & (t > 0) & (t < 1)
        if inside.any():
            d = w[inside] + s[inside, None] * u[inside] - t[inside, None] * v[inside]
            distance = min(distance, float(np.linalg.norm(d, axis=1).min()))
    return distance, 0


def duplicate_player(rig, mesh):
    second = rig.copy()
    second.name = "Review coach"
    bpy.context.collection.objects.link(second)
    second.matrix_world = PLACEMENT
    body = mesh.copy()
    body.name = "Review coach body"
    bpy.context.collection.objects.link(body)
    body.parent = second
    for modifier in body.modifiers:
        if modifier.type == "ARMATURE":
            modifier.object = second
    rally.update()
    return second, body


def measure(poses, coach_poses, info, ready, listen, before, drive_hierarchy):
    rig, mesh = coach.load_member()
    second, coach_mesh = duplicate_player(rig, mesh)
    grip = rally.bat_grip(rig)
    bat_vertices, bat_triangles = mesh_surface(rally.bat_mesh())
    _, _, normal, _, middle, _ = rally.hand_anatomy(second, "l")
    palm = middle * .67 + normal * .014

    def at(t):
        return round(t * FPS * SUBSTEPS)

    bats = [p["hand_r"] @ grip for p in poses]
    centres = [bat @ rally.BAT_CENTRE for bat in bats]
    hold = centres[at(.6):at(2.2)+1]
    palm_errors = [(PLACEMENT @ p["hand_l"] @ palm - centres[i]).length
                   for i, p in enumerate(coach_poses)]
    grab, release = (bats[at(t)].to_quaternion() for t in (.92, 1.72))
    roll = math.degrees(coach.twist_angle(release @ grab.inverted(), grab @ coach.UP))
    roll = (roll + 180) % 360 - 180
    start = rally.difference(poses[0], ready)
    end = rally.difference(poses[-1], listen)
    foot_slide = max(rally.foot_diameter([p[n].translation.xy for p in poses]) for n in FEET)
    foot_lift = max(abs(p[n].translation.z - poses[0][n].translation.z) for p in poses for n in FEET)
    root_drift = rally.foot_diameter([p["Root"].translation for p in poses])
    min_gap, gap_time, intersections, intersecting_samples = math.inf, None, 0, 0
    prop_hits = 0
    # Sample the entire exported motion at 100 Hz, starting near contact so
    # the current minimum can bound the exact surface search in later samples.
    indices = sorted(range(len(poses)), key=lambda i: abs(i - at(1.3)))
    for i in indices:
        apply_pose(rig, poses[i])
        apply_pose(second, coach_poses[i])
        coach_surface = mesh_surface(coach_mesh)
        gap, count = surface_gap(mesh_surface(mesh), coach_surface, min(min_gap, 3.))
        if gap < min_gap:
            min_gap, gap_time = gap, i / (FPS * SUBSTEPS)
        intersections += count
        intersecting_samples += bool(count)
        placement = np.asarray(bats[i])
        bat_world = bat_vertices @ placement[:3, :3].T + placement[:3, 3]
        prop_hits += bool(tree_for(coach_surface).overlap(tree_for((bat_world, bat_triangles))))
    after = hashes()
    matching_hierarchy = info.pop("hierarchy") == drive_hierarchy
    report = dict(
        length_s=(info["frames"]-1)/info["fps"], frames=info["frames"], loop=False,
        max_foot_slide_m=foot_slide, max_foot_vertical_drift_m=foot_lift, root_drift_m=root_drift,
        start_vs_ready_max_deg=start["rotation_deg"], end_vs_listen_max_deg=end["rotation_deg"],
        end_vs_listen_max_bone=max(listen, key=lambda n: rally.angle(
            poses[-1][n].to_quaternion(), listen[n].to_quaternion())),
        blade_centre_player_space_m={str(t): rally.unity(centres[at(t)]) for t in (.6, .92, 1.72, 2.2)},
        max_blade_drift_m=rally.foot_diameter(hold),
        max_blade_target_error_m=max((p-TARGET).length for p in hold),
        roll_about_handle_deg=abs(roll), signed_roll_about_handle_deg=roll,
        palm_to_blade_m={str(t): palm_errors[at(t)] for t in (.92, 1.3, 1.72)},
        max_hold_palm_to_blade_m=max(palm_errors[at(.92):at(1.72)+1]),
        min_body_mesh_gap_m=min_gap, min_body_mesh_gap_time_s=gap_time,
        body_intersecting_triangle_pairs=intersections, body_intersecting_samples=intersecting_samples,
        coach_bat_contact_intersecting_samples=prop_hits,
        review_body_count=2, review_sample_count=len(poses),
        body_gap_sample_interval_s=1/(FPS*SUBSTEPS), bone_sample_interval_s=1/(FPS*SUBSTEPS),
        coach_root_player_space_m=rally.unity(SPOT), coach_facing_player_space=rally.unity(TURN.to_3x3() @ coach.FRONT),
        fbx=dict(info, hierarchy_matches_rally=matching_hierarchy, bytes=coach.fbx_path(NAME).stat().st_size),
        member_game_qa=rally.qa_body(mesh), existing_export_count=len(before),
        existing_exports_unchanged=after == before,
        existing_exports_sha256={name: {"before": digest, "after": after.get(name)}
                                 for name, digest in before.items()},
        reference_sha256={k: {label: snapshot[coach.fbx_path(k).name]
                             for label, snapshot in (("before", before), ("after", after))}
                          for k in (DRIVE, READY, ADJUST)})
    limits = {
        "FBX": info["fps"] == FPS and info["frames"] == FRAMES and info["action_count"] == 1
        and matching_hierarchy and info["bones"] == 53 and info["action"].endswith(NAME),
        "foot plant": max(foot_slide, foot_lift) < .01,
        "root drift": root_drift < .00001,
        "blade hold": report["max_blade_drift_m"] <= .01 and report["max_blade_target_error_m"] <= .01,
        "wrist roll": abs(roll + 30) <= .5,
        "coach palm": report["max_hold_palm_to_blade_m"] <= .04,
        "body clearance": min_gap >= .05 and intersections == 0,
        "existing exports": after == before,
    }
    report["failed_limits"] = [label for label, passed in limits.items() if not passed]
    REVIEW.mkdir(parents=True, exist_ok=True)
    (REVIEW / "checks.json").write_text(json.dumps(report, indent=2) + "\n")
    print(json.dumps({k: v for k, v in report.items() if k != "member_game_qa"}), flush=True)
    return report["failed_limits"]


def render(poses, coach_poses):
    rig, mesh = coach.load_member()
    second, coach_mesh = duplicate_player(rig, mesh)
    bat = rally.bat_mesh()
    grip = rally.bat_grip(rig)
    for obj, name, colour in ((mesh, "Player teal", (.12, .48, .50)),
                              (coach_mesh, "Coach blue", (.26, .39, .70))):
        obj.data = obj.data.copy()
        obj.data.materials.clear()
        obj.data.materials.append(room.material(name, colour))
    bat.data.materials.clear()
    for title, colour in (("Edge and handle", (.57, .41, .24)), ("Red face", (.72, .045, .06)),
                          ("Black face", (.045, .052, .063))):
        bat.data.materials.append(room.material(title, colour))
    for poly in bat.data.polygons:
        if poly.center.z > .065 and abs(poly.normal.y) > .67:
            poly.material_index = 1 if poly.normal.y < 0 else 2
    rally.box("Floor", (0, -.45, -.027), (5, 5, .05), (.25, .28, .32))
    camera = rally.review_camera(400, 380)
    bpy.context.scene.display.shading.color_type = "MATERIAL"
    views = {
        "front": ((3.15, -4.5, 2.35), (-.28, -.45, .81), 2.11),
        "side": ((-5.0, -.52, 1.95), (-.28, -.46, .81), 2.11),
    }
    notes = {coach.frame(t): label for t, label in (
        (0, "Ready"), (.6, "Offer"), (.92, "Grab"), (1.32, "Mid-turn"),
        (1.72, "Release"), (2.2, "Hold"), (2.6, "Return"))}

    def stage(view, frame):
        sample = (frame - 1) * SUBSTEPS
        apply_pose(rig, poses[sample])
        apply_pose(second, coach_poses[sample])
        bat.matrix_world = rally.held_bat(rig, grip)
        rally.camera_view(camera, *views[view])
        rally.update()

    REVIEW.mkdir(parents=True, exist_ok=True)
    rally.sheet(REVIEW, NAME, list(notes), list(views), stage, notes)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--check", action="store_true")
    mode.add_argument("--render", action="store_true")
    args = parser.parse_args(coach.ARGS)
    before = hashes()
    refs = author_first("RallyAnims.blend", (READY,))
    refs.update(author_first("CoachAnims.blend", (LISTEN, ADJUST)))
    ready, _ = import_motion(READY, refs[READY], 1)
    listen, _ = import_motion(LISTEN, refs[LISTEN], 1)
    ready, listen = ready[0], listen[0]
    sample_count = (FRAMES - 1) * SUBSTEPS + 1
    coach_poses, _ = import_motion(ADJUST, refs[ADJUST], sample_count)
    _, drive, _, _, _ = coach.import_export(coach.fbx_path(DRIVE))
    baseline = coach.hierarchy(drive)
    rig, _ = coach.load_member()
    bpy.context.scene.render.fps = FPS
    offer = Offer(rig, ready, listen)
    offer.pose(1)
    first_offer = coach.world_pose(rig)
    if not (args.check or args.render):
        action = rally.make_action(rig, NAME, FRAMES, False, offer.pose)
        rally.export(rig, action, FRAMES)
    poses, info = import_motion(NAME, first_offer, sample_count)
    if args.render:
        render(poses, coach_poses)
    else:
        failures = measure(poses, coach_poses, info, ready, listen, before, baseline)
        if failures:
            raise ValueError(failures)


if __name__ == "__main__":
    rally.run_and_exit(main)
