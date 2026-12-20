"""Blender worker for build_equipment_wear.py. See that script for the CLI."""
from collections import Counter
import json
import math
import os
from pathlib import Path
import shutil
import sys
import traceback

import bmesh
import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
EQUIPMENT = Path(__file__).resolve().parents[1]
ART = EQUIPMENT.parent
TOURNAMENT = ART / "TournamentTable"
QA = Path.home() / ".claude/plugins/cache/blender-agent-skills/blender-agent-skills/1.1.0/skills"
sys.path.insert(0, str(QA / "blender-asset-qa/scripts"))
sys.path.insert(0, str(QA / "blender-export-pipelines/scripts"))
import export_asset
import qa_check

MODELS = {
    EQUIPMENT / "Tables.blend": ("Table_Club", "Table_Training", "Table_Competition", "Table_Mini"),
    TOURNAMENT / "TournamentTable.blend": ("Table_Tournament",),
}


def extents(points):
    return [tuple(fn(p[i] for p in points) for i in range(3)) for fn in (min, max)]


def bounds_uv(layer):
    return [[round(fn(uv.uv[i] for uv in layer.data), 7) for i in range(2)] for fn in (min, max)]


def expected_net_uv(vertex, normal, bounds):
    """Project both broad faces along +Y / +Z. Clip closed side walls through a lower gutter."""
    lo, hi = bounds
    x, y, z = [(vertex[i] - lo[i]) / (hi[i] - lo[i]) for i in range(3)]
    axis = max(range(3), key=lambda i: abs(normal[i]))
    if axis == 0:
        return y, z
    gutter_lo, gutter_span = .005, .012
    if axis == 1:  # Thin end along X; keep UV area nonzero.
        return x, gutter_lo + gutter_span * z
    return y, gutter_lo + gutter_span * x


def net_matches(ob):
    layer = ob.data.uv_layers.active
    points = [ob.matrix_world @ v.co for v in ob.data.vertices]
    bounds = extents(points)
    normal_matrix = ob.matrix_world.to_3x3()
    return all((layer.data[i].uv - Vector(expected_net_uv(
        points[ob.data.loops[i].vertex_index], normal_matrix @ poly.normal, bounds))).length < 1e-5
        for poly in ob.data.polygons for i in poly.loop_indices)


def update_net(ob):
    layer = ob.data.uv_layers.active
    previous = bounds_uv(layer)
    bounds = extents([v.co for v in ob.data.vertices])
    changed = 0
    for poly in ob.data.polygons:
        for i in poly.loop_indices:
            vertex = ob.data.vertices[ob.data.loops[i].vertex_index].co
            uv = Vector(expected_net_uv(vertex, poly.normal, bounds))
            if (layer.data[i].uv - uv).length > 1e-6:
                layer.data[i].uv = uv
                changed += 1
    assert net_matches(ob) and bounds_uv(layer) == [[0, 0], [1, 1]]
    return {"layer": layer.name, "before_bounds": previous,
            "after_bounds": bounds_uv(layer), "changed_loops_this_run": changed,
            "planar_faces": 2, "gutter_faces": 4,
            "layout": "Local +Y/U and +Z/V; two overlapping broad faces; four narrow caps packed into the transparent bottom gutter."}


def mesh_children(root):
    return sorted((ob for ob in root.children if ob.type == "MESH"), key=lambda ob: ob.name)


def matrix_rows(matrix, precision=None):
    if precision is None:
        return tuple(tuple(row) for row in matrix)
    return tuple(tuple(round(v, precision) for v in row) for row in matrix)


def source_state(roots):
    return {ob.name: (ob.parent.name if ob.parent else None, matrix_rows(ob.matrix_basis),
                      ob.hide_render, ob.name in bpy.context.scene.objects,
                      None if ob.type != "MESH" else (
                          tuple(tuple(v.co) for v in ob.data.vertices),
                          tuple(tuple(e.vertices) for e in ob.data.edges),
                          tuple((tuple(p.vertices), p.material_index, p.use_smooth) for p in ob.data.polygons),
                          tuple(s.material.name for s in ob.material_slots),
                          tuple((layer.name, layer.active, layer.active_render,
                                 tuple(tuple(loop.uv) for loop in layer.data)
                                 if not any(s.name == "Net" for s in ob.material_slots) else ())
                                for layer in ob.data.uv_layers)))
            for root in roots for ob in (root, *mesh_children(root))}


def qa_summary(qa):
    return {key: qa[key] for key in ("pass", "errors", "warnings", "ground_z")}


def check_meshes(root, baseline):
    children = mesh_children(root)
    names = [ob.name for ob in children]
    full = qa_check.run(objects=names, profile="game", uv=False)
    assert full == baseline, (root.name, full["errors"], baseline["errors"])
    net = bpy.data.objects[root.name + "_Net"]
    uv = qa_check.run(objects=[net.name], profile="game", uv=True)
    stats = uv["objects"][net.name]
    assert uv["pass"] and stats["uv_zero_area_faces"] == stats["uv_oob_pct"] == 0, uv
    vertices = [ob.matrix_world @ v.co for ob in children for v in ob.data.vertices]
    lo, hi = extents(vertices)
    return {
        "triangles": sum(m["tris"] for m in full["objects"].values()),
        "material_slots": [s.material.name for ob in children for s in ob.material_slots],
        "dimensions_xyz_m": [round(b-a, 6) for a, b in zip(lo, hi)],
        "pivot_xyz_m": list(root.matrix_world.translation),
        "qa_game_full_uv_disabled_for_legacy_non_net_meter_uvs": qa_summary(full),
        "qa_game_full_exact_match_before_after": True,
        "qa_game_net_uv_enabled": qa_summary(uv) | {
            key: value for key, value in stats.items() if key.startswith("uv_")},
    }


def canonical(poly, mesh, uvs=None):
    points = [tuple(round(float(c), 6) for c in mesh.vertices[mesh.loops[i].vertex_index].co)
              for i in poly.loop_indices]
    if uvs is not None:
        points = [(*pt, *(round(c, 6) for c in uvs.data[i].uv)) for pt, i in zip(points, poly.loop_indices)]
    start = points.index(min(points))
    return (poly.material_index, poly.use_smooth, tuple(points[start:] + points[:start]))


def inspect_fbx(path, name):
    """Import references and exports independently, then compare actual triangle inventories."""
    bpy.ops.wm.read_homefile(use_empty=True)
    assert bpy.ops.import_scene.fbx(filepath=str(path)) == {"FINISHED"}, path
    bpy.context.view_layer.update()
    root = bpy.context.scene.objects[name]
    children = mesh_children(root)
    assert root.type == "EMPTY" and set(bpy.context.scene.objects) == {root, *children}
    net = bpy.data.objects[name + "_Net"]
    ob_state = {}
    geometry = {}
    non_net_uv = {}
    for ob in (root, *children):
        ob_state[ob.name] = (ob.type, ob.parent.name if ob.parent else None,
                            matrix_rows(ob.matrix_world, 7), matrix_rows(ob.matrix_basis, 7),
                            tuple(s.material.name for s in ob.material_slots))
        if ob.type == "MESH":
            geometry[ob.name] = Counter(canonical(p, ob.data) for p in ob.data.polygons)
            if ob != net:
                non_net_uv[ob.name] = Counter(canonical(p, ob.data, ob.data.uv_layers.active)
                                             for p in ob.data.polygons)
    return ob_state, geometry, non_net_uv, net_matches(net)


def shader_material(name, colour, roughness):
    mat = bpy.data.materials.new(name)
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*colour, 1)
    bsdf.inputs["Roughness"].default_value = roughness
    return mat


def net_material():
    mat = shader_material("Net texture review", (.035, .035, .039), .79)
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    bsdf = nodes.get("Principled BSDF")
    uv = nodes.new("ShaderNodeUVMap")
    uv.uv_map = "UVMap"
    image = nodes.new("ShaderNodeTexImage")
    image.extension = "EXTEND"
    links.new(uv.outputs["UV"], image.inputs["Vector"])
    links.new(image.outputs["Color"], bsdf.inputs["Base Color"])
    clip = nodes.new("ShaderNodeMath")
    clip.operation = "GREATER_THAN"
    clip.inputs[1].default_value = .5
    links.new(image.outputs["Alpha"], clip.inputs[0])
    face = nodes.new("ShaderNodeNewGeometry")
    front = nodes.new("ShaderNodeMath")
    front.operation = "LESS_THAN"
    front.inputs[1].default_value = .5
    links.new(face.outputs["Backfacing"], front.inputs[0])
    opaque = nodes.new("ShaderNodeMath")
    opaque.operation = "MULTIPLY"
    links.new(clip.outputs[0], opaque.inputs[0])
    links.new(front.outputs[0], opaque.inputs[1])
    mix = nodes.new("ShaderNodeMixShader")
    links.new(opaque.outputs[0], mix.inputs[0])
    links.new(nodes.new("ShaderNodeBsdfTransparent").outputs[0], mix.inputs[1])
    links.new(bsdf.outputs[0], mix.inputs[2])
    links.new(mix.outputs[0], nodes.get("Material Output").inputs["Surface"])
    return mat, image


def point_at(ob, target):
    ob.rotation_euler = (Vector(target) - ob.location).to_track_quat("-Z", "Y").to_euler()


def area(name, location, energy, size, target):
    data = bpy.data.lights.new(name, "AREA")
    data.energy, data.shape, data.size = energy, "DISK", size
    ob = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(ob)
    ob.location = location
    point_at(ob, target)


def render_club(blend, working):
    bpy.ops.wm.open_mainfile(filepath=str(blend))
    scene = bpy.context.scene
    club = bpy.data.objects["Table_Club"]
    for ob in scene.objects:
        if ob != club and ob.parent != club:
            ob.hide_render = True
    # In-memory review copy only. The painted playing lines remain visible.
    white = bpy.data.objects["Table_Club_White"]
    white.data = white.data.copy()
    bm = bmesh.new()
    bm.from_mesh(white.data)
    legacy_tape = [f for f in bm.faces if all(v.co.z > .8 for v in f.verts)]
    assert len(legacy_tape) == 6
    bmesh.ops.delete(bm, geom=legacy_tape, context="FACES")
    bm.to_mesh(white.data)
    bm.free()

    net = bpy.data.objects["Table_Club_Net"]
    mat, image = net_material()
    image.inputs["Vector"].links[0].from_node.uv_map = net.data.uv_layers.active.name
    net.data.materials[0] = mat
    floor = bpy.data.meshes.new("Sports floor")
    floor.from_pydata([(-100, -100, 0), (100, -100, 0), (100, 100, 0), (-100, 100, 0)], [], [(0, 1, 2, 3)])
    floor.update()
    floor_mat = shader_material("ART-001 hall floor", (.24, .047, .035), .68)
    nodes = floor_mat.node_tree.nodes
    surface = nodes.new("ShaderNodeTexImage")
    surface.image = bpy.data.images.load(str(ART / "Hall/export/textures/T_SportsFloor.png"))
    coords = nodes.new("ShaderNodeTexCoord")
    scale = nodes.new("ShaderNodeVectorMath")
    scale.operation = "SCALE"
    scale.inputs["Scale"].default_value = .36
    links = floor_mat.node_tree.links
    links.new(coords.outputs["Object"], scale.inputs[0])
    links.new(scale.outputs[0], surface.inputs["Vector"])
    links.new(surface.outputs["Color"], nodes.get("Principled BSDF").inputs["Base Color"])
    floor.materials.append(floor_mat)
    scene.collection.objects.link(bpy.data.objects.new(floor.name, floor))

    scene.world = bpy.data.worlds.new("Hall ambient")
    scene.world.use_nodes = True
    scene.world.node_tree.nodes["Background"].inputs["Color"].default_value = (.58, .63, .73, 1)
    scene.world.node_tree.nodes["Background"].inputs["Strength"].default_value = .32
    area("Large key", (2.1, -3.4, 5), 650, 5, (0, 0, .6))
    area("Hall fill", (2.4, 4, 3.2), 310, 4.5, (0, 0, .7))
    area("Overhead", (-2.4, .65, 4.8), 500, 4, (0, 0, .4))

    camera_data = bpy.data.cameras.new("Net review camera")
    camera = bpy.data.objects.new(camera_data.name, camera_data)
    scene.collection.objects.link(camera)
    scene.camera = camera
    camera_data.type = "ORTHO"
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 24
    scene.cycles.use_denoising = True
    scene.render.resolution_x = 800
    scene.render.resolution_y = 400
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"
    scene.view_settings.view_transform = "AgX"
    scene.view_settings.look = "AgX - Medium High Contrast"
    for state in ("new", "worn"):
        image.image = bpy.data.images.load(str(EQUIPMENT / "NetTextures" / f"net_{state}.png"))
        for view, azimuth, elevation, centre, scale in (
            ("front", 0, 6, (0, 0, .70), 2.19),
            ("angle", 30, 18, (0, 0, .55), 2.73),
        ):
            a, e = map(math.radians, (azimuth, elevation))
            camera.location = Vector(centre) + 6 * Vector((math.cos(a)*math.cos(e),
                                                           -math.sin(a)*math.cos(e), math.sin(e)))
            point_at(camera, centre)
            camera_data.ortho_scale = scale
            scene.render.filepath = str(working / f"{state}_{view}.png")
            bpy.ops.render.render(write_still=True)


def run(working, review_only):
    results = {}
    staged = {}
    for source, names in MODELS.items():
        bpy.ops.wm.open_mainfile(filepath=str(source))
        roots = [bpy.data.objects[name] for name in names]
        before = source_state(roots)
        for root in roots:
            name = root.name
            net = bpy.data.objects[name + "_Net"]
            assert not review_only or net_matches(net), name
            baseline = qa_check.run(objects=[ob.name for ob in mesh_children(root)], profile="game", uv=False)
            uv = update_net(net)
            result = results[name] = check_meshes(root, baseline)
            result["net_uv"] = uv
            result["legacy_tape"] = "Six existing White faces above Z=.8 m. Masked only in the in-memory review scene."
            target = source.parent / "export" / f"{name}.fbx"
            if review_only:
                result["fbx_reexported_this_run"] = False
                result["fbx_bytes"] = target.stat().st_size
                continue
            reference = (target if source.parent == TOURNAMENT else
                         ART.parent / "Assets/Trainoro/Art/Models/Equipment" / target.name)
            exported = working / target.name
            exported_result = export_asset.run(preset="unity", objects=[name], out=str(exported), no_anim=True)
            assert exported_result["ok"], exported_result
            result["fbx_reexported_this_run"] = True
            result["fbx_bytes"] = exported.stat().st_size
            staged[name] = (reference, exported, target)
        assert before == source_state(roots), source
        if not review_only:
            bpy.context.preferences.filepaths.save_version = 0
            blend_stage = working / source.name
            bpy.ops.wm.save_as_mainfile(filepath=str(blend_stage), copy=True)
            bpy.ops.wm.open_mainfile(filepath=str(blend_stage))
            assert before == source_state([bpy.data.objects[name] for name in names]), source
            assert all(net_matches(bpy.data.objects[name + "_Net"]) for name in names)
            staged[source] = blend_stage
    for name in results:
        if review_only:
            continue
        reference, exported, target = staged[name]
        stock = inspect_fbx(reference, name)
        actual = inspect_fbx(exported, name)
        for index, field in enumerate(("pivots, transforms, hierarchy and slots", "triangle geometry", "non-Net UVs")):
            assert stock[index] == actual[index], (name, field)
        assert actual[3], (name, "FBX net UV mismatch")
        results[name]["fbx_round_trip"] = {
            "reference": str(reference.relative_to(ART.parent)),
            "match": ["pivots, transforms, hierarchy and slots", "wound triangles", "non-Net UVs"],
            "net_uv_projection_match": True,
        }
    club = next(iter(MODELS))
    render_club(club if review_only else staged[club], working)
    if not review_only:
        for source in MODELS:
            shutil.copyfile(staged[source], source)
        for name in results:
            _, exported, target = staged[name]
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(exported, target)
    (working / "model_checks.json").write_text(json.dumps({
        "blender": bpy.app.version_string,
        "tables": results,
        "alpha_clip": .5,
        "review_angles": {"front_azimuth_deg": 0, "angle_azimuth_deg": 30},
        "integration": "Existing White tape must be masked when using the texture tape. Use URP Cull Back on the thin closed net box. Clamp V. For URP x2 detail albedo, sample the authored sRGB PNG code values without GPU sRGB decoding so #808080 reads as approximately 0.5.",
    }, indent=2) + "\n")


if __name__ == "__main__":
    try:
        args = sys.argv[sys.argv.index("--") + 1:]
        run(Path(args[0]), "--review-only" in args)
    except Exception:
        traceback.print_exc()
        code = 1
    else:
        code = 0
    sys.stdout.flush()
    sys.stderr.flush()
    os._exit(code)
