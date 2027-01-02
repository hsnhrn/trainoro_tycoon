"""CHAR-011 review pictures: looks side by side. blender -b -P render_look.py -- OUT.png VIEW[,VIEW] NAME NAME ...   views: front side back three play walk"""
import bpy, sys, math
from pathlib import Path
from mathutils import Vector
ROOT = Path(__file__).resolve().parents[1]; a = sys.argv[sys.argv.index("--") + 1:]; out, views, names = a[0], a[1].split(","), a[2:]
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
sc.render.engine = "CYCLES"; sc.cycles.samples = 24; sc.cycles.use_denoising = True; sc.render.threads_mode = "FIXED"; sc.render.threads = 8
sc.world = bpy.data.worlds.new("w"); sc.world.use_nodes = True; bg = next(n for n in sc.world.node_tree.nodes if n.type == "BACKGROUND"); bg.inputs[0].default_value = (.7, .74, .8, 1); bg.inputs[1].default_value = .55
sc.view_settings.view_transform = "Standard"
for at, p, s in (((-2, -4, 3.4), 85, 2), ((3, -2, 2.5), 40, 2), ((0, 3, 3.5), 60, 2)):
    l = bpy.data.lights.new("l", "AREA"); l.energy = p; l.size = s; o = bpy.data.objects.new("l", l); sc.collection.objects.link(o); o.location = at; o.rotation_euler = (Vector((0, 0, 1.5)) - o.location).to_track_quat("-Z", "Y").to_euler()
cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 85
import tempfile, os, json
from mathutils import Matrix
POSES = json.loads((ROOT / "review/cloth_pose_sources.json").read_text())
def walk_pose(rig, label):
    """The clip rests with the arms straight out, our bodies with the arms half down: bring each bone to the clip's rest first."""
    pose = POSES[label]["bones"]; turn = {}
    for b, q in pose.items():
        if b not in rig.data.bones: continue
        own = rig.data.bones[b]; rest = Matrix(q["rest"]).to_3x3(); arm = any(w in b for w in ("arm", "hand", "thumb", "index", "middle", "ring", "pinky"))
        lift = (own.tail_local - own.head_local).rotation_difference(rest.col[1]).to_matrix() if arm else Matrix.Identity(3)
        turn[b] = Matrix(q["pose"]).to_3x3() @ rest.inverted() @ lift
    def go(b):
        if b.name in turn: b.matrix = Matrix.LocRotScale(b.matrix.translation, turn[b.name].to_quaternion() @ b.bone.matrix_local.to_quaternion(), None); bpy.context.view_layer.update()
        for c in b.children: go(c)
    for b in rig.pose.bones:
        if not b.parent: go(b)
OUTFIT = os.environ.get('OUTFIT', 'Sport1')   # Sport1 Sport2 Sport3 Street
tiles = []; tmp = tempfile.mkdtemp(dir=str(ROOT / "work"))
for n in names:
    with bpy.data.libraries.load(str(ROOT / (n + ".blend"))) as (src, dst): dst.objects = [o for o in src.objects if o == n or o in (n + "_Body", n + "_Mesh", n + "_Outfit_" + OUTFIT)]
    obs = list(dst.objects); rig = next(o for o in obs if o.type == "ARMATURE")
    for o in obs: sc.collection.objects.link(o); o.hide_render = False
    act = None
    if "play" in views or "walk" in views:
        with bpy.data.libraries.load(str(ROOT / "Member_A.blend")) as (src, dst): dst.actions = [x for x in src.actions if x == "TT_Rally_Forehand" or "Walk" in x][:3]
        act = list(dst.actions)
    for v in views:
        rig.animation_data_clear(); [setattr(b, "matrix_basis", b.matrix_basis.Identity(4)) for b in rig.pose.bones]; sc.frame_set(1)
        if v in ("play", "walk"):
            x = next((q for q in act if ("Forehand" in q.name) == (v == "play")), None)
            if x: rig.animation_data_create(); rig.animation_data.action = x; rig.animation_data.action_slot = x.slots[0]; r = x.frame_range; sc.frame_set(round(r[0] + .4 * (r[1] - r[0])))
        if v == "walk":   # the game's own walk clip, as sampled by extract_cloth_poses.py
            walk_pose(rig, "walk_contact")
        bpy.context.view_layer.update(); h = rig.matrix_world @ rig.pose.bones["head"].head
        full = v in ("play", "walk", "full"); t = h + Vector((0, 0, -float(os.environ.get("DOWN", .72)) if full else .06)); ang = {"front": 0, "three": 35, "side": 90, "back": 180}.get(v, float(os.environ.get("ANGLE", 25))); d = float(os.environ.get("DIST", 6.6)) if full else 1.3
        cam.location = t + Vector((math.sin(math.radians(ang)) * d, -math.cos(math.radians(ang)) * d, .05)); cam.rotation_euler = (t - cam.location).to_track_quat("-Z", "Y").to_euler()
        sc.render.resolution_x, sc.render.resolution_y = 480, 560 if not full else 720; f = os.path.join(tmp, f"{len(tiles):02d}.png"); sc.render.filepath = f; bpy.ops.render.render(write_still=True); tiles.append(f)
    for o in obs: bpy.data.objects.remove(o, do_unlink=True)
open(os.path.join(tmp, "list"), "w").write("\n".join(tiles)); print("TILES", tmp, len(names), len(views))
