"""MATCH-006: light seated spectators for the back rows (three bodies; sitting, clapping, cheering; about 450 triangles).
Headless: blender -b --factory-startup -P this_file. Writes export/crowd.json (read by ArenaBuilder) and a review picture.
Regions (one palette row each): 0 skin, 1 hair, 2 top, 3 trousers, 4 shoes."""
import json, math
from pathlib import Path
import bpy
from mathutils import Matrix, Vector

ROOT = Path(__file__).resolve().parents[3]
OUT = ROOT / "ArtSource/Arenas"
ANIMS = ROOT / "ArtSource/Animations/Own/RoomAnims.blend"
SEAT = .46  # top of the seat (m)
POSES = {"sit": ("TT_Spectator_Clap", 0), "clap": ("TT_Spectator_Clap", 1.2), "cheer": ("TT_Spectator_Cheer", None)}
HEAD = ("head", "neck_01")


def load(name):
    bpy.ops.wm.read_homefile(use_empty=True)
    with bpy.data.libraries.load(str(ROOT / f"ArtSource/Characters/{name}.blend")) as (src, dst):
        dst.objects = [name, f"{name}_Body", f"{name}_Outfit_Street"]
    for ob in dst.objects:
        bpy.context.collection.objects.link(ob)
        ob.hide_set(False)
    with bpy.data.libraries.load(str(ANIMS)) as (src, dst):
        dst.actions = ["TT_Spectator_Clap", "TT_Spectator_Cheer"]
    rig = bpy.data.objects[name]
    rig.animation_data_clear()
    rig.matrix_world = Matrix.Identity(4)
    for b in rig.pose.bones:
        b.matrix_basis = Matrix.Identity(4)
        b.rotation_mode = "QUATERNION"
    bpy.context.view_layer.update()
    return rig, bpy.data.objects[f"{name}_Body"], bpy.data.objects[f"{name}_Outfit_Street"]


def main_bone(ob):
    names = {g.index: g.name for g in ob.vertex_groups}
    return [names[max(v.groups, key=lambda g: g.weight).group] if v.groups else "pelvis" for v in ob.data.vertices]


def sampler(name):
    im = bpy.data.images.load(str(ROOT / f"Assets/Trainoro/Art/Characters/{name}/{name}_Atlas.png"))
    w, h = im.size
    px = im.pixels[:]

    def at(uv):
        i = (int(uv[1] % 1 * h) * w + int(uv[0] % 1 * w)) * 4
        return px[i:i + 3]
    return at


def keep(ob, wanted):
    """Only the faces whose region isn't None; the region goes into a face attribute that survives decimation as a material."""
    me = ob.data
    regions = [wanted(p) for p in me.polygons]
    me.materials.clear()
    for k in range(5):
        me.materials.append(bpy.data.materials.get(f"R{k}") or bpy.data.materials.new(f"R{k}"))
    for p, r in zip(me.polygons, regions):
        p.material_index = r if r is not None else 0
        p.select = r is None
    bpy.context.view_layer.objects.active = ob
    for o in bpy.context.selected_objects:
        o.select_set(False)
    ob.select_set(True)
    for v in me.vertices:
        v.select = False
    for e in me.edges:
        e.select = False
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_mode(type="FACE")
    bpy.ops.mesh.delete(type="FACE")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=.0008)
    bpy.ops.mesh.quads_convert_to_tris()
    bpy.ops.object.mode_set(mode="OBJECT")


def decimate(ob, target):
    n = len(ob.data.polygons)
    m = ob.modifiers.new("Light", "DECIMATE")
    m.ratio = min(1, target / n)
    m.use_collapse_triangulate = True
    while ob.modifiers[0] != m:
        ob.modifiers.move(len(ob.modifiers) - 1, 0)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.modifier_apply(modifier="Light")


def copy_of(ob, name):
    c = ob.copy()
    c.data = ob.data.copy()
    c.name = name
    bpy.context.collection.objects.link(c)
    return c


def build(name):
    rig, body, outfit = load(name)
    for ob in (body, outfit):
        if ob.data.shape_keys:
            ob.shape_key_clear()
    at = sampler(name)
    uv = body.data.uv_layers.active.data
    skin = [at(uv[l].uv) for p in body.data.polygons for l in (p.loop_start,)]
    bones, obones = main_bone(body), main_bone(outfit)
    head_z = rig.data.bones["head"].head_local.z

    def part(p, b):
        return [b[v] for v in p.vertices]

    def head_region(p):
        if not all(n in HEAD for n in part(p, bones)):
            return None
        r, g, b = skin[p.index]
        return 1 if max(r, g, b) < .40 or p.center.z > head_z + .19 else 0

    def hand_region(p):
        return 0 if all(n.startswith(("hand_", "thumb", "index", "middle", "ring", "pinky")) for n in part(p, bones)) else None

    def cloth_region(p):
        n = part(p, obones)
        if all(x.startswith(("foot", "ball")) for x in n):
            return 4
        if all(x.startswith(("thigh", "calf", "foot", "ball")) for x in n) or p.center.z < rig.data.bones["pelvis"].head_local.z - .06:
            return 3
        return 2

    head, hands = copy_of(body, "Head"), copy_of(body, "Hands")
    keep(head, head_region); keep(hands, hand_region); keep(outfit, cloth_region)
    decimate(head, 130); decimate(hands, 48); decimate(outfit, 270)
    parts = (head, hands, outfit)
    out = {"name": name, "poses": {}}
    rig.animation_data_create()
    fps = 25
    for pose, (action, second) in POSES.items():
        act = bpy.data.actions[action]
        rig.animation_data.action = act
        if act.slots:
            rig.animation_data.action_slot = act.slots[0]
        first, last = map(int, act.frame_range)
        if second is None:  # the highest hands
            best = max(range(first, last + 1), key=lambda f: (bpy.context.scene.frame_set(f), rig.pose.bones["hand_l"].head.z + rig.pose.bones["hand_r"].head.z)[1])
        else:
            best = first + round(second * fps)
        bpy.context.scene.frame_set(best)
        deps = bpy.context.evaluated_depsgraph_get()
        pelvis = rig.pose.bones["pelvis"].head
        verts, tris, regions = [], [], []
        for ob in parts:
            ev = ob.evaluated_get(deps)
            me = ev.to_mesh()
            seen = {}
            for p in me.polygons:
                for k in range(1, len(p.vertices) - 1):
                    tri = []
                    for v in (p.vertices[0], p.vertices[k], p.vertices[k + 1]):
                        key = (v, p.material_index)
                        if key not in seen:
                            seen[key] = len(verts)
                            verts.append(ev.matrix_world @ me.vertices[v].co)
                            regions.append(p.material_index)
                        tri.append(seen[key])
                    tris += tri
            ev.to_mesh_clear()
        # The hips on the seat; tall or short, everybody sits on the same chair.
        bottom = min(v.z for v in verts if abs(v.x - pelvis.x) < .16 and abs(v.y - pelvis.y) < .10)
        shift = Vector((-pelvis.x, -pelvis.y, SEAT - bottom))
        # Unity: x = -x, y = z, z = -y; the winding turns round with it.
        out["poses"][pose] = [round(c, 4) for v in verts for c in (-(v + shift).x, (v + shift).z, -(v + shift).y)]
        if pose == "sit":
            out["regions"] = regions
            out["tris"] = [i for t in range(0, len(tris), 3) for i in (tris[t], tris[t + 2], tris[t + 1])]
        assert len(regions) == len(out["regions"])
        print("POSE", name, pose, "frame", best, "verts", len(verts), "tris", len(tris) // 3, "height", round(max(v.z for v in verts) + shift.z, 2), "feet", round(min(v.z for v in verts) + shift.z, 2), flush=True)
    return out


def review(bodies):
    bpy.ops.wm.read_homefile(use_empty=True)
    colours = [(.75, .52, .40), (.10, .06, .04), (.15, .35, .75), (.12, .13, .18), (.8, .8, .8)]
    mats = []
    for k, c in enumerate(colours):
        m = bpy.data.materials.new(f"R{k}")
        m.diffuse_color = (*c, 1)
        mats.append(m)
    for i, b in enumerate(bodies):
        for j, (pose, v) in enumerate(b["poses"].items()):
            me = bpy.data.meshes.new(pose)
            t = b["tris"]
            me.from_pydata([(-v[n], -v[n + 2], v[n + 1]) for n in range(0, len(v), 3)], [], [(t[n], t[n + 2], t[n + 1]) for n in range(0, len(t), 3)])
            for m in mats:
                me.materials.append(m)
            for p in me.polygons:
                p.material_index = b["regions"][p.vertices[0]]
            o = bpy.data.objects.new(pose, me)
            o.location = (i * 2.9 + j * .95, 0, 0)
            bpy.context.collection.objects.link(o)
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    bpy.context.collection.objects.link(cam)
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = 9
    cam.location = (3.85, -8, 3.4)
    cam.rotation_euler = (Vector((3.85, 0, .85)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    s = bpy.context.scene
    s.camera = cam
    s.render.engine = "BLENDER_WORKBENCH"
    s.display.shading.color_type = "MATERIAL"
    s.render.resolution_x, s.render.resolution_y = 1800, 460
    s.render.filepath = str(OUT / "crowd_review.png")
    bpy.ops.render.render(write_still=True)


bodies = [build(n) for n in ("Member_B", "Member_D", "Member_E")]
(OUT / "export/crowd.json").write_text(json.dumps({"bodies": [
    {"name": b["name"], "regions": b["regions"], "tris": b["tris"], "sit": b["poses"]["sit"], "clap": b["poses"]["clap"], "cheer": b["poses"]["cheer"]} for b in bodies]}))
review(bodies)
