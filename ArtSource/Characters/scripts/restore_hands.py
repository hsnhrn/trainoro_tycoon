"""KI-213: whole hands for the bodies whose hands were cut away as "covered by clothes" (cloth_hair_fixes.hide_body).

blender --background --python restore_hands.py -- NAME...
The damaged hands of NAME_Mesh are cut off at the wrist and new ones, taken from the untouched MPFB body in the same
.blend (same place, same bone weights), are put on. Their skin is painted into the atlases (export and Assets). Writes the
.blend, the FBX and the atlases.
"""
import importlib.util
import json
import subprocess
import sys
import tempfile
from pathlib import Path

import bmesh
import bpy

HERE = Path(__file__).resolve().parent
CHARACTERS = HERE.parent
ASSETS = CHARACTERS.parents[1] / "Assets/Trainoro/Art/Characters"
HELPERS = Path.home() / ".claude/plugins/cache/blender-agent-skills/blender-agent-skills/1.1.0/skills"
DIGITS = ("thumb", "index", "middle", "ring", "pinky")
TRIS_PER_HAND = 800
CUT, LAP = -.004, -.060     # the old mesh ends here along forearm -> hand (m from the wrist), the new one reaches back this far
RECT = (4 / 1024, 516 / 1024, 504 / 1024)  # build_character.RECTS["skin"]: atlas = offset + uv * scale


def body_copy(human, rig):
    """The untouched body as one plain mesh in the rig's space, only its deform weights."""
    for mod in human.modifiers:
        mod.show_viewport = mod.type == "MASK"
    human.hide_viewport = False
    human.hide_set(False)
    bpy.context.view_layer.update()
    mesh = bpy.data.meshes.new_from_object(human.evaluated_get(bpy.context.evaluated_depsgraph_get()),
                                           preserve_all_data_layers=True, depsgraph=bpy.context.evaluated_depsgraph_get())
    mesh.transform(rig.matrix_world.inverted() @ human.matrix_world)
    obj = bpy.data.objects.new("Hands", mesh)
    if not obj.vertex_groups:
        for g in human.vertex_groups:
            obj.vertex_groups.new(name=g.name)
    return obj


def along(rig, side):
    wrist = rig.data.bones[f"hand_{side}"].head_local
    elbow = rig.data.bones[f"lowerarm_{side}"].head_local
    axis = (wrist - elbow).normalized()
    return lambda p: (p - wrist).dot(axis) if (p - wrist).length < .30 else None


def keep_only(obj, test):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if not all(test(v.co) for v in f.verts)], context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.to_mesh(obj.data)
    bm.free()


def restore(name):
    blend = CHARACTERS / f"{name}.blend"
    bpy.ops.wm.open_mainfile(filepath=str(blend))
    mesh, rig, human = bpy.data.objects[f"{name}_Mesh"], bpy.data.objects[name], bpy.data.objects["Human"]
    source_rig = human.find_armature()
    rig.data.pose_position = source_rig.data.pose_position = "REST"
    before = len(mesh.data.polygons)
    to_rig = rig.matrix_world.inverted() @ mesh.matrix_world
    sides = {s: along(rig, s) for s in "lr"}

    # 1. Off with the old hands (skin faces only: cuffs and trousers have their own atlas quarter).
    bm = bmesh.new()
    bm.from_mesh(mesh.data)
    uv = bm.loops.layers.uv["Atlas"]
    gone = []
    for f in bm.faces:
        if any(l[uv].uv.x > .5 or l[uv].uv.y < .5 for l in f.loops):
            continue
        for d in sides.values():
            t = [d(to_rig @ v.co) for v in f.verts]
            if all(x is not None for x in t) and max(t) > CUT and min(t) > LAP + .015:  # a long one reaching further back stays
                gone.append(f)
                break
    bmesh.ops.delete(bm, geom=gone, context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.to_mesh(mesh.data)
    bm.free()

    # 2. The body's own hands, lighter.
    hands = body_copy(human, source_rig)
    bpy.context.scene.collection.objects.link(hands)
    keep_only(hands, lambda p: any((d(p) or -9) > LAP - .012 for d in sides.values()))
    bones = {b.name for b in rig.data.bones}
    for g in list(hands.vertex_groups):
        if g.name not in bones:
            hands.vertex_groups.remove(g)
    for o in bpy.context.selected_objects:
        o.select_set(False)
    bpy.context.view_layer.objects.active = hands
    hands.select_set(True)
    hands.data.calc_loop_triangles()
    ratio = min(1, 2 * TRIS_PER_HAND / len(hands.data.loop_triangles))
    mod = hands.modifiers.new("Lighter", "DECIMATE")
    mod.ratio = ratio
    mod.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=mod.name)
    mod = hands.modifiers.new("Triangles", "TRIANGULATE")
    bpy.ops.object.modifier_apply(modifier=mod.name)
    # The overlap at the wrist lies a little under the arm's skin / inside the cuff.
    for v in hands.data.vertices:
        for s, d in sides.items():
            t = d(v.co)
            if t is not None and t < CUT:
                wrist = rig.data.bones[f"hand_{s}"].head_local
                axis = (wrist - rig.data.bones[f"lowerarm_{s}"].head_local).normalized()
                centre = wrist + axis * t
                out = v.co - centre
                v.co -= out.normalized() * min(.0016, .0005 + (CUT - t) * .04)
    layer = hands.data.uv_layers.active
    layer.name = "Atlas"
    for extra in [l.name for l in hands.data.uv_layers if l.name != "Atlas"]:
        hands.data.uv_layers.remove(hands.data.uv_layers[extra])
    layer = hands.data.uv_layers["Atlas"]
    for l in layer.data:
        l.uv = (RECT[0] + l.uv.x * RECT[2], RECT[1] + l.uv.y * RECT[2])
    tris = [[tuple(layer.data[i].uv) for i in p.loop_indices] for p in hands.data.polygons]
    for p in hands.data.polygons:
        p.use_smooth = True
        p.material_index = 0
    hands.data.materials.clear()
    hands.data.materials.append(mesh.data.materials[0])
    for a in [a.name for a in hands.data.attributes if not a.is_internal and not a.is_required and a.name not in ("Atlas",)]:
        if a in mesh.data.attributes:
            continue
        try:
            hands.data.attributes.remove(hands.data.attributes[a])
        except RuntimeError:
            pass
    added = len(hands.data.polygons)

    # 3. One mesh again.
    hands.matrix_world = rig.matrix_world.copy()
    mesh.hide_set(False)
    mesh.hide_viewport = False
    bpy.context.view_layer.objects.active = mesh
    mesh.select_set(True)
    hands.select_set(True)
    bpy.ops.object.join()
    bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
    bpy.ops.object.vertex_group_normalize_all(lock_active=False)

    # 4. Skin under the new faces.
    image = next(n.image for n in bpy.data.materials["Human.body"].node_tree.nodes if n.type == "TEX_IMAGE")
    source = bpy.path.abspath(image.filepath)
    with tempfile.NamedTemporaryFile("w", suffix=".json", delete=False) as f:
        json.dump(tris, f)
    atlases = [str(p) for p in (CHARACTERS / "export" / name / f"{name}_Atlas.png", ASSETS / name / f"{name}_Atlas.png")]
    painted = json.loads(subprocess.run(["/usr/bin/python3", str(HERE / "paint_hand_skin.py"), source, f.name, *atlases],
                                        check=True, capture_output=True, text=True).stdout)
    Path(f.name).unlink()

    rig.data.pose_position = "POSE"
    human.hide_set(True)
    human.hide_viewport = False
    weight = max(abs(sum(g.weight for g in v.groups) - 1) for v in mesh.data.vertices)
    result = dict(name=name, before=before, removed=len(gone), added=added, after=len(mesh.data.polygons), painted=painted, weight_error=weight,
                  groups=len(mesh.vertex_groups), bones=len(rig.data.bones), slots=len(mesh.material_slots))
    assert result["after"] <= 10000 and weight < 1e-4 and result["slots"] == 1, result
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(blend), compress=True)
    helper = HELPERS / "blender-export-pipelines/scripts/export_asset.py"
    spec = importlib.util.spec_from_file_location("character_export", helper)
    exporter = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(exporter)
    out = exporter.run(preset="unity_skeletal", objects=[name], out=str(CHARACTERS / "export" / name / f"{name}.fbx"), no_anim=True)
    assert out["ok"], out
    print("@@", json.dumps(result))


for who in sys.argv[sys.argv.index("--") + 1:]:
    restore(who)
