"""ANIM-009 (STAFF-003): TT_Staff_SitRead, a staff member sitting on the ART-024 staff chair reading a newspaper.

Blender -b -t 4 -P build_staff_rest.py            bake, export and check
Blender -b -t 4 -P build_staff_rest.py -- --render  also render the contact sheet
Reuses the ANIM-003 seated helpers (build_room_anims). The paper itself is placed in Unity between the two fists
(Person.PlaceNewspaper), so it fits every body; checks.json records the hand spacing it must span.
"""
import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import build_room_anims as ra
from build_rally_anims import ART, OUT, FPS, make_action, export, snapshot, difference, foot_diameter, update, set_rotation, sheet, camera_view, run_and_exit

NAME = "TT_Staff_SitRead"
STEPS = 150                     # 6 s at 25 fps
SEAT_TOP = .465                 # ART-024 staff chair cushion top
SEAT_CENTRE_DEPTH = .265        # seat centre from the chair's back (model depth)
REVIEW = OUT / "review/ANIM-009"
CHAIR = ART / "ClubItems/export/StaffChair.fbx"
PAPER = ART / "ClubItems/export/Newspaper.fbx"


def hold(t):
    """Wrist targets (rig space: +x the left, -y forward, z up): the paper held open at chest height, a page turn
    (right hand to the spine and back) at 2.4-3.6 s, and a slow scan down the page."""
    turn = ra.stage_gate(t, .40, .47, .53, .60)
    scan = .012 * math.sin(math.tau * t * 2)
    left = Vector((.25, -.40, .90 + scan))
    right = Vector((-.25, -.40, .90 + scan)).lerp(Vector((-.04, -.42, .92)), turn)
    return left, right, turn


def pose(rig, rest, angles, t):
    for bone in rig.pose.bones:
        bone.matrix_basis.identity()
    rig.pose.bones["Root"].location.z = -rig.data.bones["Root"].head_local.z
    update()
    hip = Vector((0, .07, SEAT_TOP + .097))  # back on the seat, near the backrest
    lean = 6 + 1.5 * math.sin(math.tau * t)
    ra.seated_torso(rig, rest, angles, hip, lean, 0)
    errors = {}
    for side, s in (("l", 1), ("r", -1)):
        errors["foot_" + side] = ra.shoe(rig, rest, side, (s * .14, -.33, .008), 0, s * 8)
    left, right, turn = hold(t)
    errors["hand_l"] = ra.setting_hand(rig, rest, "l", left, (0, -.28, .96), (-1, 0, 0), .42, (.70, .45, -.55))
    errors["hand_r"] = ra.setting_hand(rig, rest, "r", right, (0, -.28, .96), (1, 0, 0), .42 - .2 * turn, (-.70, .45, -.55))
    # Looking down at the page, a little towards the turning hand.
    set_rotation(rig, "head", ra.rz(-8 * turn) @ ra.rx(-14 + 4 * math.sin(math.tau * t * 2)) @ rest["head"].to_quaternion())
    update()
    return errors


def fist(rig, side):
    hand = rig.pose.bones["hand_" + side]
    middle = rig.pose.bones["middle_01_" + side]
    return (hand.head + middle.head) / 2


def build(render):
    REVIEW.mkdir(parents=True, exist_ok=True)
    angles = ra.seat_rest_angles(ra.reference())
    rig, mesh, rest = ra.room_rig()
    reach = {}

    def key(frame):
        for k, v in pose(rig, rest, angles, ((frame - 1) % STEPS) / STEPS).items():
            reach[k] = max(reach.get(k, 0), v)

    action = make_action(rig, NAME, STEPS + 1, True, key)
    scene = bpy.context.scene
    scene.frame_set(1)
    start = snapshot(rig)
    feet_z, hips, spacing, roots = [], [], [], []
    for f in range(1, STEPS + 2):
        scene.frame_set(f)
        feet_z += [rig.pose.bones["foot_" + s].head.z for s in "lr"]
        hips.append(rig.pose.bones["pelvis"].head.z - SEAT_TOP)
        spacing.append((fist(rig, "l") - fist(rig, "r")).length)
        roots.append(rig.pose.bones["Root"].head.copy())
    seam = difference(start, snapshot(rig))
    path = export(rig, action, STEPS + 1)
    report = dict(clip=NAME, frames=[1, STEPS + 1], fps=FPS, duration_s=STEPS / FPS, fbx=str(path.relative_to(ART.parent)),
                  seat_top_m=SEAT_TOP, root_at_seat_centre_depth_m=SEAT_CENTRE_DEPTH,
                  max_unreachable_target_m=reach, seam=seam, root_drift_m=foot_diameter(roots),
                  ankle_height_range_m=[min(feet_z), max(feet_z)], pelvis_above_seat_m=[min(hips), max(hips)],
                  fist_spacing_m=[min(spacing), max(spacing)], page_turn_s=[2.4, 3.6],
                  paper="placed between the fists in Unity (Person.PlaceNewspaper); Newspaper.fbx is 0.55 m wide")
    limits = {"targets reached": max(reach.values()) <= .02, "loop seam": seam["rotation_deg"] < 1,
              "root drift": report["root_drift_m"] < 1e-4, "pelvis on the seat": .05 <= min(hips) and max(hips) <= .14}
    report["limits"] = limits
    report["failed_limits"] = [k for k, ok in limits.items() if not ok]
    (REVIEW / "checks.json").write_text(json.dumps(report, indent=2, default=str) + "\n")
    print("SITREAD", json.dumps({k: report[k] for k in ("max_unreachable_target_m", "pelvis_above_seat_m", "fist_spacing_m", "failed_limits")}), flush=True)
    if render:
        render_sheet(rig, action)
    assert not report["failed_limits"], report["failed_limits"]


def render_sheet(rig, action):
    sys.path.insert(0, str(ART / "Characters/scripts"))
    from render_sportswear import setup
    from render_workwear import plane
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(CHAIR), use_anim=False)
    for o in set(bpy.data.objects) - before:
        if o.parent is None:
            o.location = (0, SEAT_CENTRE_DEPTH, 0)  # seat centre under the root
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(PAPER), use_anim=False)
    paper = next(o for o in set(bpy.data.objects) - before if o.parent is None)
    base = paper.matrix_world.copy()
    plane()
    sc, camera = setup()
    sc.render.resolution_x, sc.render.resolution_y = 388, 345
    sc.cycles.samples = 6
    views = {"front": ((1.6, -4.6, 2.2), (0, -.2, .85), 2.1), "side": ((4.8, -.3, 1.6), (0, -.15, .8), 2.0)}
    shots = [1, 31, 61, 70, 76, 90, 151]
    notes = {1: "start", 31: "reading", 61: "turn reach", 70: "at spine", 76: "turn back", 90: "reading", 151: "seam"}

    def stage(view, f):
        bpy.context.scene.frame_set(f)
        l, r = fist(rig, "l"), fist(rig, "r")
        mid = (l + r) / 2
        # Review only: the spine's foot below the fists' midpoint, pages opening towards the reader (+y here).
        from mathutils import Matrix
        paper.matrix_world = Matrix.Translation(mid + Vector((0, -.05, -.20))) @ Matrix.Rotation(math.pi, 4, 'Z') @ base
        camera_view(camera, *views[view])
        update()

    sheet(REVIEW, NAME, shots, list(views), stage, notes)


def main():
    build("--render" in sys.argv)


if __name__ == "__main__":
    run_and_exit(main)
