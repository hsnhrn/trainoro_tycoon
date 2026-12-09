"""ART-006 model source, FBX exports and QA. Run using Blender 5.2.3 in background.

  blender -b --python-exit-code 1 -P build_sites.py -- build
  blender -b --python-exit-code 1 -P build_sites.py -- verify

Run make_textures.py before build. Use --qa-dir to override the local helper location.
"""
import argparse
import json
import math
from pathlib import Path
import sys

import bmesh
import bpy
from mathutils import Vector

BASE = Path(__file__).resolve().parents[1]
sys.dont_write_bytecode = True
sys.path.insert(0, str(BASE.parent / "Equipment/scripts"))
import kit

QA_DIR = Path.home() / ".claude/plugins/cache/blender-agent-skills/blender-agent-skills/1.1.0/skills/blender-asset-qa/scripts"
WALL = "Land_BrickRed"
SLATE = "Land_RoofSlate"
CLAY = "Land_RoofTile"
GLASS = "Land_Window"
TRIM = "White"
COLOURS = {
    WALL: (0.47, 0.20, 0.15), "Land_BrickBrown": (0.40, 0.27, 0.19),
    "Land_BrickYellow": (0.70, 0.59, 0.42), "Land_Render": (0.86, 0.82, 0.73),
    GLASS: (0.14, 0.20, 0.24), "Land_Door": (0.13, 0.22, 0.19),
    SLATE: (0.22, 0.23, 0.26), CLAY: (0.45, 0.22, 0.15),
    "Land_Awning": (0.62, 0.14, 0.12), "Land_AwningB": (0.12, 0.32, 0.30),
    "Land_Barn": (0.42, 0.14, 0.10), "Land_Concrete": (0.66, 0.65, 0.62),
    "Land_PanelWhite": (0.90, 0.90, 0.88),
    "White": (0.88, 0.87, 0.81), "Metal": (0.23, 0.26, 0.28),
    "Wood": (0.47, 0.36, 0.24), "Roof": (0.32, 0.34, 0.35),
}
kit.MATS.update({name: (*rgb, 1) for name, rgb in COLOURS.items()})

# Width, depth, eaves, ridge rise, triangles, material slots. Prop eaves are overall heights.
SPEC = {
    "House_Terrace": (5.4, 9.0, 6.6, 2.2, 400, 4),
    "House_Terrace_B": (5.4, 9.0, 6.6, 2.2, 400, 4),
    "Shop_Terrace": (5.8, 9.0, 7.0, 2.2, 450, 5),
    "Shop_Terrace_B": (5.8, 9.0, 7.0, 2.2, 450, 5),
    "House_Detached": (10.0, 8.0, 6.2, 2.2, 600, 4),
    "Farmhouse": (9.0, 7.0, 5.6, 2.4, 500, 4),
    "Barn": (10.0, 16.0, 7.0, 3.4, 400, 3),
    "RoofUnits": (3.0, 1.5, 1.2, 0, 200, 2),
    "Planter_Tree": (2.0, 2.0, 0.5, 0, 120, 1),
    "Fence_Wood_3m": (3.0, 0.18, 1.1, 0, 120, 1),
}
HOUSES = {name for name in SPEC if name.startswith(("House", "Shop"))} | {"Farmhouse"}


def srgb_linear(value):
    return value / 12.92 if value <= 0.04045 else ((value + 0.055) / 1.055) ** 2.4


def solid(builder, material, points, faces):
    mesh = builder.bms[material]
    vertices = [mesh.verts.new(point) for point in points]
    shell = [mesh.faces.new([vertices[i] for i in face]) for face in faces]
    bmesh.ops.recalc_face_normals(mesh, faces=shell)


def prism(builder, material, section, transform, ends):
    count = len(section)
    points = [transform(a, b, edge) for edge in ends for a, b in section]
    faces = [tuple(reversed(range(count))), tuple(range(count, 2 * count))]
    faces += [(i, (i + 1) % count, (i + 1) % count + count, i + count) for i in range(count)]
    solid(builder, material, points, faces)


def pitched(builder, wall, roof, w, front, rear, eave, rise,
            ridge_along_depth=False, insets=(0.10, 0.10, 0.015), edge_start=0):
    """Gable end walls reach inside a single closed roof skin."""
    if ridge_along_depth:
        low, high, ends = -w / 2, w / 2, (front, rear)
        transform = lambda a, z, end: (a, end, z)
    else:
        low, high, ends = front, rear, (-w / 2, w / 2)
        transform = lambda a, z, end: (end, a, z)
    mid = (low + high) / 2
    roof_ends = (ends[0] + edge_start, ends[1])
    lf, rf, end_inset = insets
    body_ends = (ends[0] + end_inset, ends[1] - end_inset)
    roof_section = [(low, eave), (mid, eave + rise), (high, eave),
                    (high, eave - 0.115), (mid, eave + rise - 0.155), (low, eave - 0.115)]
    # Keep the wall cap continuously inside the roof shell along both slopes.
    left_wall_top = eave + rise * lf / (mid - low) - 0.06
    right_wall_top = eave + rise * rf / (high - mid) - 0.06
    body_section = [(low + lf, 0), (high - rf, 0), (high - rf, right_wall_top),
                    (mid, eave + rise - 0.06), (low + lf, left_wall_top)]
    prism(builder, wall, body_section, transform, body_ends)
    prism(builder, roof, roof_section, transform, roof_ends)
    return low + lf if not ridge_along_depth else front + end_inset, high - rf


def closed_rings(builder, material, rings):
    count = len(rings[0])
    faces = []
    for r in range(len(rings)):
        a, b = r * count, ((r + 1) % len(rings)) * count
        faces.extend((a + i, a + (i + 1) % count, b + (i + 1) % count, b + i) for i in range(count))
    solid(builder, material, [point for ring in rings for point in ring], faces)


def opening(builder, wall_xy, angle, z, width, height, *, fill=GLASS, trim=TRIM, sill=True, mullion=False, lintel=False):
    """Bevel-free joinery with a 53 mm setback behind the visible frame, over a closed wall."""
    c, s = math.cos(angle), math.sin(angle)

    def point(u, v, elevation):
        return wall_xy[0] + c * u - s * v, wall_xy[1] + s * u + c * v, elevation

    def ring(w, h, v):
        return [point(w * a / 2, v, z + h * b / 2) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]

    border = 0.073 if width < 2 else 0.086
    inner_w, inner_h = width - 2 * border, height - 2 * border
    closed_rings(builder, trim, [ring(width, height, 0.020), ring(width, height, -0.084),
                                  ring(inner_w, inner_h, -0.084), ring(inner_w, inner_h, 0.020)])
    builder.box(fill, point(0, -0.012, z), (inner_w + 0.025, 0.038, inner_h + 0.025), rot_z=angle)
    if sill:
        builder.box(trim, point(0, -0.057, z - height / 2 + 0.038),
                    (width + 0.19, 0.172, 0.097), rot_z=angle)
    if lintel:
        builder.box(trim, point(0, -0.035, z + height / 2 + 0.029),
                    (width + 0.14, 0.145, 0.129), rot_z=angle)
    if mullion:
        builder.box(trim, point(0, -0.040, z), (0.048, 0.042, inner_h + 0.009), rot_z=angle)


def chimney(builder, roof, x, y, roof_top, chimney_top, wall=WALL):
    builder.box(wall, (x, y, (roof_top - 0.37 + chimney_top - 0.13) / 2),
                (0.62, 0.54, chimney_top - 0.13 - roof_top + 0.37))
    builder.box(roof, (x, y, chimney_top - 0.095), (0.74, 0.66, 0.19))


def porch(builder, x, facade, front_edge, roof, post, height=2.57):
    span = facade - front_edge
    builder.box(roof, (x, front_edge + span * 0.55, height), (1.75, span * 1.10, 0.19))
    builder.box(post, (x, front_edge + span * 0.55, 0.077), (1.57, span * 0.99, 0.154))
    for delta in (-0.65, 0.65):
        builder.box(post, (x + delta, front_edge + 0.14, (height + 0.12) / 2),
                    (0.14, 0.14, height - 0.12))


def terrace(builder, model, shop=False, alternate=False):
    w, d, eave, rise, _, _ = SPEC[model]
    forward_inset = 0.76 if shop else 0.136
    # Roof ends within the module width and the side masonry stays uninterrupted.
    front, _ = pitched(builder, WALL, SLATE, w, -d / 2 + (0.65 if shop else 0),
                       d / 2, eave, rise, insets=(0.11 if shop else forward_inset, 0.10, 0.015),
                       edge_start=0.005)
    upper = [(-1.48, 1.26), (1.37, 1.04)] if alternate else [(-1.23, 1.12), (1.23, 1.12)]
    for x, width in upper:
        opening(builder, (x, front), 0, eave - 1.48, width, 1.37,
                mullion=shop or alternate, lintel=not shop)
    chimney(builder, SLATE, (-1 if alternate else 1) * (w / 2 - 0.55),
            0.9 if alternate else 0.66, eave + rise - 0.55, eave + rise + 0.64)
    if shop:
        direction = -1 if alternate else 1
        opening(builder, (0.63 * direction, front), 0, 1.57, 3.68, 2.12,
                mullion=True, sill=False)
        opening(builder, (-1.88 * direction, front), 0, 1.24, 1.02, 2.32, sill=False)
        builder.box(TRIM, (0, front - 0.09, 3.18), (5.16, 0.23, 0.40))
        awning = "Land_AwningB" if alternate else "Land_Awning"
        profile = [(front + 0.023, 2.985), (-d / 2, 2.68), (-d / 2, 2.53),
                   (-d / 2 + 0.13, 2.53), (-d / 2 + 0.13, 2.61), (front + 0.023, 2.89)]
        prism(builder, awning, profile, lambda y, z, x: (x, y, z), (-2.57, 2.57))
    else:
        door = 0.96 if alternate else -1.78
        lower = [(-1.58, 1.38), (1.94, 0.78)] if alternate else [(-0.15, 1.05), (1.48, 1.26)]
        for x, width in lower:
            opening(builder, (x, front), 0, 1.84, width, 1.42, lintel=True)
        opening(builder, (door, front), 0, 1.16, 1.06, 2.22, sill=False)


def detached(builder):
    w, d, eave, rise, _, _ = SPEC["House_Detached"]
    front, back = pitched(builder, WALL, CLAY, w, -3.2, d / 2, eave, rise,
                          insets=(0.14, 0.13, 0.15))
    for x, z, width, height in [(-2.87, 1.75, 1.76, 1.42), (-2.87, 4.65, 1.54, 1.39),
                                (1.9, 4.65, 1.70, 1.39)]:
        opening(builder, (x, front), 0, z, width, height, mullion=(z < 2))
    opening(builder, (-1.9, back), math.pi, 4.55, 1.48, 1.25)
    opening(builder, (2.2, back), math.pi, 1.78, 1.88, 1.43)
    opening(builder, (-4.85, 0.2), -math.pi / 2, 4.41, 1.22, 1.24)
    opening(builder, (4.85, 1.5), math.pi / 2, 4.59, 1.18, 1.24)
    opening(builder, (-0.53, front), 0, 1.25, 1.03, 2.19, sill=False)
    porch(builder, -0.53, front, -d / 2, CLAY, TRIM)
    # A ribbed sectional door sits on the driveway side.
    builder.box(GLASS, (4.873, -0.65, 1.195), (0.092, 2.70, 2.20))
    for z in (0.78, 1.53):
        builder.box(TRIM, (4.919, -0.65, z), (0.016, 2.62, 0.025))
    chimney(builder, CLAY, -2.94, 1.35, eave + rise - 0.52, eave + rise + 0.52)


def farmhouse(builder):
    w, d, eave, rise, _, _ = SPEC["Farmhouse"]
    front, rear = pitched(builder, WALL, CLAY, w, -2.86, d / 2, eave, rise,
                           insets=(0.14, 0.13, 0.153))
    for x in (-2.70, 2.35):
        for z, h in ((1.80, 1.39), (4.15, 1.21)):
            opening(builder, (x, front), 0, z, 1.27, h, mullion=(z < 2))
    opening(builder, (0.19, front), 0, 1.20, 1.03, 2.13, sill=False)
    opening(builder, (-1.50, rear), math.pi, 4.15, 1.17, 1.17)
    porch(builder, 0.19, front, -d / 2, CLAY, TRIM, height=2.70)
    for x, top in [(-3.13, 8.55), (3.21, 8.66)]:
        chimney(builder, CLAY, x, 0.76, 7.69, top)


def barn(builder):
    w, d, eave, rise, _, _ = SPEC["Barn"]
    material = "Land_Barn"
    front, _ = pitched(builder, material, SLATE, w, -d / 2, d / 2, eave, rise, True,
                       insets=(0.13, 0.13, 0.135))
    # A vertical board-and-batten rhythm spans the long faces and splits the gable siding.
    for side in (-1, 1):
        for y in (-6.85, -4.18, -1.51, 1.16, 3.83, 6.50):
            builder.box(material, (side * 4.882, y, 3.52), (0.058, 0.105, 6.78))
        for x in (3.15, 3.98, 4.62):
            high = eave + rise * (1 - x / 5) - 0.19
            builder.box(material, (side * x, front - 0.022, (high + 0.12) / 2),
                        (0.095, 0.074, high - 0.12))
    for side in (-1, 1):
        builder.box("Wood", (side * 1.31, front - 0.048, 2.00), (2.55, 0.115, 3.85))
        builder.box("Wood", (side * 1.31, front - 0.101, 2.00),
                    (0.095, 0.049, 3.92), rot_y=side * 0.52)
    builder.box("Wood", (0, front - 0.056, 4.07), (5.49, 0.154, 0.26))


def roof_units(builder):
    metal, roof = "Metal", "Roof"
    builder.box(roof, (-0.58, 0, 0.095), (1.84, 1.5, 0.19))
    builder.box(metal, (-0.58, -0.03, 0.57), (1.64, 1.25, 0.83))
    builder.box(roof, (-0.58, -0.03, 1.045), (1.73, 1.32, 0.15))
    for z in (0.40, 0.53, 0.66, 0.79):
        builder.box(roof, (-0.58, -0.658, z), (1.14, 0.062, 0.049))
    duct = [(0.19, 0.28), (1.09, 0.28), (1.09, 0.66), (0.67, 0.66), (0.39, 0.84), (0.19, 0.84)]
    prism(builder, roof, duct, lambda x, z, y: (x, y, z), (-0.31, 0.25))
    builder.box(metal, (0.86, 0.074, 0.167), (0.44, 0.42, 0.334))
    builder.box(roof, (1.27, 0.53, 0.075), (0.46, 0.39, 0.15))
    builder.cyl(metal, (1.27, 0.53, 0.64), 0.137, 1.04, segments=8)
    builder.cyl(roof, (1.27, 0.53, 1.156), 0.203, 0.088, segments=8)
    # Intersect the duct pedestal and vent footing below the visible metalwork.
    builder.box(metal, (1.045, 0.29, 0.13), (0.35, 0.35, 0.104))


def planter(builder):
    material = "Land_Concrete"

    def square(half, z):
        return [(x * half, y * half, z) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]

    profile = [square(0.91, 0), square(0.987, 0.10), square(0.987, 0.42),
               square(1.0, 0.45), square(1.0, 0.485), square(0.981, 0.50),
               square(0.805, 0.50), square(0.782, 0.472), square(0.782, 0.26)]
    points = [point for ring in profile for point in ring]
    top = (len(profile) - 1) * 4
    faces = [(3, 2, 1, 0), (top, top + 1, top + 2, top + 3)]
    for a in range(0, top, 4):
        faces.extend((a + i, a + (i + 1) % 4, a + 4 + (i + 1) % 4, a + 4 + i) for i in range(4))
    solid(builder, material, points, faces)


def fence(builder):
    # One post per span. The open rail ends meet the post of the next copy at x = 1.5 m.
    post = [(-1.50, 0), (-1.32, 0), (-1.32, 1.025), (-1.41, 1.10), (-1.50, 1.025)]
    prism(builder, "Wood", post, lambda x, z, y: (x, y, z), (-0.09, 0.09))
    for z in (0.37, 0.78):
        builder.box("Wood", (0.065, 0, z), (2.87, 0.085, 0.14))


def geometry(builder, name):
    if name.startswith(("House_Terrace", "Shop_Terrace")):
        terrace(builder, name, shop=name.startswith("Shop"), alternate=name.endswith("_B"))
    else:
        {"House_Detached": detached, "Farmhouse": farmhouse, "Barn": barn, "RoofUnits": roof_units,
         "Planter_Tree": planter, "Fence_Wood_3m": fence}[name](builder)


def clear():
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1
    bpy.context.preferences.filepaths.save_version = 0


def metre_uv(obj):
    uv = obj.data.uv_layers[0]
    uv.name = "MetreUV"
    roof = obj.data.materials[0].name in (SLATE, CLAY)
    for poly in obj.data.polygons:
        n = poly.normal
        axis = max(range(3), key=lambda i: abs(n[i]))
        u, v = [(Vector((0, 1, 0)), Vector((0, 0, 1))),
                (Vector((1, 0, 0)), Vector((0, 0, 1))),
                (Vector((1, 0, 0)), Vector((0, 1, 0)))][axis]
        if roof and 0.12 < abs(n.z) < 0.99:
            u = Vector((-n.y, n.x, 0)).normalized()
            if u.x < -0.0001 or (abs(u.x) < 0.0001 and u.y < 0):
                u.negate()
            v = n.cross(u).normalized()
            if v.z < 0:
                v.negate()
        coords = [obj.data.vertices[obj.data.loops[i].vertex_index].co for i in poly.loop_indices]
        projected = [(co.dot(u), co.dot(v)) for co in coords]
        a, b, c = projected
        assert abs((b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])) > 1e-10
        for index, value in zip(poly.loop_indices, projected):
            uv.uv[index].vector = value


def finish(builder, name):
    for mesh in builder.bms.values():
        bmesh.ops.triangulate(mesh, faces=list(mesh.faces))
    root, parts = builder.finish(name)
    root["front_axis"] = "Blender -Y"
    root["source"] = "ART-006 original procedural geometry"
    for obj in parts:
        mat = obj.data.materials[0]
        if name in HOUSES and mat.name == WALL:
            obj.name = obj.data.name = f"{name}_Wall"
        rgba = (*[srgb_linear(v) for v in COLOURS[mat.name]], 1)
        mat.diffuse_color = rgba
        shader = mat.node_tree.nodes.get("Principled BSDF")
        shader.inputs["Base Color"].default_value = rgba
        shader.inputs["Roughness"].default_value = 0.27 if mat.name == GLASS else 0.73
        shader.inputs["Metallic"].default_value = 0.48 if mat.name == "Metal" else 0
        metre_uv(obj)
        obj.data.uv_layers.active = obj.data.uv_layers.new(name="LightmapUV")
    bpy.ops.object.select_all(action="DESELECT")
    for obj in parts:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(65), island_margin=0.018, scale_to_bounds=True)
    bpy.ops.object.mode_set(mode="OBJECT")
    return root, parts


def export(root, parts):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in [root, *parts]:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(filepath=str(BASE / "export" / f"{root.name}.fbx"), use_selection=True,
                             object_types={"EMPTY", "MESH"}, global_scale=1, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                             bake_space_transform=False, use_mesh_modifiers=True, mesh_smooth_type="FACE",
                             add_leaf_bones=False, bake_anim=False, path_mode="AUTO", use_custom_props=True)


def metrics(root, parts):
    bpy.context.view_layer.update()
    points = [obj.matrix_world @ vertex.co for obj in parts for vertex in obj.data.vertices]
    low = [round(min(p[i] for p in points), 6) for i in range(3)]
    high = [round(max(p[i] for p in points), 6) for i in range(3)]
    children = {}
    for obj in parts:
        obj.data.calc_loop_triangles()
        children[obj.name] = {"material": obj.data.materials[0].name, "triangles": len(obj.data.loop_triangles),
                              "uv_layers": [uv.name for uv in obj.data.uv_layers]}
    w, d, eave, rise, tri_budget, mat_budget = SPEC[root.name]
    materials = {child["material"] for child in children.values()}
    tris = sum(child["triangles"] for child in children.values())
    size = [round(hi - lo, 6) for lo, hi in zip(low, high)]
    assert low[2] == 0 and root.location.length < 1e-5, (root.name, low, list(root.location))
    assert abs(low[0] + high[0]) < 0.051 and abs(low[1] + high[1]) < 0.051, (root.name, low, high)
    assert tris <= tri_budget and len(parts) == len(materials) <= mat_budget, (root.name, tris, children)
    assert materials <= COLOURS.keys(), children
    if root.name in HOUSES:
        assert children[f"{root.name}_Wall"]["material"] == WALL, children
    for name, entry in children.items():
        assert name in (f"{root.name}_{entry['material']}", f"{root.name}_Wall"), name
        assert entry["uv_layers"] == ["MetreUV", "LightmapUV"], entry
    assert abs(size[0] - w) <= 0.05 and abs(size[1] - d) <= 0.05, (root.name, size)
    if rise:
        assert any(abs(p.z - eave) < 1e-5 for p in points), (root.name, "eaves")
        assert any(abs(p.z - (eave + rise)) < 1e-5 for p in points), (root.name, "ridge")
    else:
        assert abs(size[2] - eave) <= 0.05, (root.name, size)
    return dict(triangles=tris, material_count=len(materials), children=children,
                bounds_min_m=low, bounds_max_m=high, dimensions_m=size,
                eaves_ridge_m=[eave, eave + rise] if rise else None,
                fbx_bytes=(BASE / "export" / f"{root.name}.fbx").stat().st_size)


def write_review(name, value):
    (BASE / "review" / name).write_text(json.dumps(value, indent=2) + "\n")


def shade_texture(material, entry, packed=True):
    path = BASE / "textures" / entry["file"]
    image = bpy.data.images.load(str(path), check_existing=True)
    if packed and not image.packed_file:
        image.pack()
    tree = material.node_tree
    tex = tree.nodes.new("ShaderNodeTexImage")
    tex.image, tex.location = image, (-280, 100)
    scale = tree.nodes.new("ShaderNodeVectorMath")
    scale.operation = "MULTIPLY"
    scale.inputs[1].default_value = (*entry["unity_texture_scale"], 1)
    scale.location = (-500, 100)
    uv = tree.nodes.new("ShaderNodeUVMap")
    uv.uv_map, uv.location = "MetreUV", (-720, 100)
    tree.links.new(uv.outputs["UV"], scale.inputs[0])
    tree.links.new(scale.outputs["Vector"], tex.inputs["Vector"])
    tree.links.new(tex.outputs["Color"], tree.nodes.get("Principled BSDF").inputs["Base Color"])


def build(qa_check):
    clear()
    reports, checks = {}, {}
    for number, name in enumerate(SPEC):
        builder = kit.Builder()
        geometry(builder, name)
        root, parts = finish(builder, name)
        check = qa_check.run(objects=[obj.name for obj in parts], profile="game")
        checks[name] = check
        for obj in parts:
            obj.data.uv_layers.active_index = 0
            obj.data.uv_layers[0].active_render = True
        export(root, parts)
        reports[name] = metrics(root, parts)
        print("QA", name, json.dumps({"errors": check["errors"], "warnings": check["warnings"]}), flush=True)
        collection = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(collection)
        for obj in [root, *parts]:
            for old in list(obj.users_collection):
                old.objects.unlink(obj)
            collection.objects.link(obj)
        root.location = ((number % 4 - 1.5) * 13, (1 - number // 4) * 18, 0)
    write_review("qa.json", checks)
    write_review("metrics.json", reports)
    manifest = json.loads((BASE / "textures" / "texture_manifest.json").read_text())
    for entry in manifest.values():
        material = bpy.data.materials.get(entry["material"])
        if material and material.name != GLASS:
            shade_texture(material, entry)
    for obj in bpy.context.selected_objects:
        obj.select_set(False)
    bpy.ops.wm.save_as_mainfile(filepath=str(BASE / "Sites.blend"), compress=True)
    assert all(check["pass"] for check in checks.values()), "Asset QA failed"


def verify():
    expected = json.loads((BASE / "review" / "metrics.json").read_text())
    output = {}
    for name in SPEC:
        clear()
        for mat in list(bpy.data.materials):
            bpy.data.materials.remove(mat)
        bpy.ops.import_scene.fbx(filepath=str(BASE / "export" / f"{name}.fbx"))
        root = bpy.data.objects[name]
        assert root.type == "EMPTY" and root.parent is None and all(abs(v - 1) < 1e-5 for v in root.scale)
        parts = list(root.children)
        assert len(bpy.context.scene.objects) == 1 + len(parts)
        assert all(obj.type == "MESH" and len(obj.material_slots) == 1 for obj in parts)
        actual = metrics(root, parts)
        assert actual == expected[name], (name, actual, expected[name])
        output[name] = actual
    write_review("fbx_readback.json", output)
    print(f"FBX readback checks passed for {len(output)} exports", flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("mode", choices=["build", "verify"])
    parser.add_argument("--qa-dir", type=Path, default=QA_DIR)
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:])
    if args.mode == "build":
        sys.path.insert(0, str(args.qa_dir))
        import qa_check
        build(qa_check)
    else:
        verify()
