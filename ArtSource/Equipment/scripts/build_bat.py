"""Build and review the ART-009 bat in headless Blender.

Use -- --build-only for the asset, -- --review with a saved .blend for selected
views, or -- --verify-export for FBX readback. The default builds and renders.
"""
import argparse
import json
import math
from pathlib import Path
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from build_tables import TOP_Z, build as build_table
from kit import Builder

BASE = Path(__file__).resolve().parents[1]
NAME = "TableTennisBat"
MESH_NAME = f"{NAME}_Bat"
FBX = BASE / "export" / f"{NAME}.fbx"
ATLAS = BASE / "textures/T_Bat.png"
REVIEW = BASE / "review/art009"
QA_HELPERS = Path("/home/hsn548/.claude/plugins/cache/blender-agent-skills/blender-agent-skills/1.1.0/skills/blender-asset-qa/scripts")
SIZE, PAD = 128, 2
# Inclusive texel centres, from the bottom left. Each island has its own extruded gutter.
RECTS = {
    "red": (4, 69, 58, 124),
    "black": (68, 69, 124, 124),
    "red_rim": (4, 60, 124, 62),
    "black_rim": (4, 52, 124, 54),
    "blade_wood": (4, 44, 124, 46),
    "grip": (4, 15, 124, 37),
    "butt": (4, 4, 31, 9),
}
SEGMENTS = 29
NECK_Z, TIP_Z = 0.0485, 0.2065
BUTT_Z = -NECK_Z
INSET = 0.001
GRIP_RINGS = (
    (0.0345, 0.033, 0.020, 0.0028),
    (-0.0085, 0.0295, 0.024, 0.0033),
    (-0.0455, 0.038, 0.025, 0.0036),
    (BUTT_Z, 0.0344, 0.0216, 0.0030),
)
STUDIO_VIEWS = {
    "front": (0, -0.8, 0), "back": (0, 0.8, 0),
    "side": (0.8, 0, 0), "three_quarter": (0.43, -0.68, 0.20),
}
TABLE_VIEWS = ("table_1m", "table_5m")


def grain(x, y, rng):
    phase = x * 44 + 0.44 * np.sin(y * 6 + x * 21) + 0.24 * np.cos(x * 13 - y * 4)
    return 0.024 * np.sin(phase * math.tau) + 0.018 * np.sin(x * 99 + y * 3) + rng.normal(0, 0.008, x.shape)


def atlas_colour(name, x, y, rng, grip_u):
    if name.startswith(("red", "black")):
        front = name in ("red", "black")
        colour = (0.75, 0.052, 0.089) if name.startswith("red") else (0.085, 0.084, 0.090)
        stipple = rng.normal(0, 0.010 if front else 0.006, x.shape)
        layer = 0 if front else -0.024 + 0.012 * np.cos(y * math.tau)
        rubber = np.array(colour) + (stipple + layer)[..., None]
        if front:
            return rubber
        # A narrow exposed plywood lip at the wider end of the bevel.
        towards_wood = y if name == "red_rim" else 1 - y
        lip = np.clip((towards_wood - 0.5) * 2, 0, 1)[..., None]
        return rubber * (1 - lip) + (np.array((0.79, 0.62, 0.42)) + stipple[..., None]) * lip
    if name == "blade_wood":
        ply = 0.026 * np.cos(y * math.tau * 2) + 0.014 * np.cos(y * math.tau)
        return np.array((0.79, 0.62, 0.42)) + (ply + grain(y, x, rng) * 0.6)[..., None]
    maple = np.array((0.76, 0.59, 0.39))
    walnut = np.array((0.55, 0.37, 0.23))
    strip = np.zeros_like(x)
    for start, end in [(grip_u[0], grip_u[1]), (grip_u[4], grip_u[5])] if name == "grip" else [(0.0, 1.0)]:
        across = (x - start) / (end - start)
        strip = np.maximum(strip, np.clip((0.158 - np.abs(across - 0.5)) / 0.035, 0, 1))
    return maple + strip[..., None] * (walnut - maple) + grain(x, y, rng)[..., None]


def make_atlas(grip_u):
    rng = np.random.default_rng(9009)
    rgb = np.full((SIZE, SIZE, 3), (0.36, 0.26, 0.18))
    occupied = np.zeros((SIZE, SIZE), dtype=bool)
    for name, (x0, y0, x1, y1) in RECTS.items():
        y, x = np.mgrid[y0:y1 + 1, x0:x1 + 1]
        pixels = atlas_colour(name, (x - x0) / (x1 - x0), (y - y0) / (y1 - y0), rng, grip_u)
        rows, cols = slice(y0 - PAD, y1 + PAD + 1), slice(x0 - PAD, x1 + PAD + 1)
        assert not occupied[rows, cols].any(), f"Overlapping atlas gutters: {name}"
        occupied[rows, cols] = True
        rgb[rows, cols] = np.pad(pixels, ((PAD, PAD), (PAD, PAD), (0, 0)), mode="edge")
    image = bpy.data.images.new("T_Bat.png", width=SIZE, height=SIZE, alpha=False)
    image.colorspace_settings.name = "sRGB"
    rgba = np.ones((SIZE, SIZE, 4), dtype=np.float32)
    rgba[:, :, :3] = np.clip(rgb, 0, 1)
    image.pixels.foreach_set(rgba.ravel())
    image.filepath_raw = str(ATLAS)
    image.file_format = "PNG"
    image.save()
    bpy.data.images.remove(image)
    image = bpy.data.images.load(str(ATLAS), check_existing=False)
    image.pack()
    return image


def uv(region, u, v):
    x0, y0, x1, y1 = RECTS[region]
    return (x0 + (x1 - x0) * u + 0.5) / SIZE, (y0 + (y1 - y0) * v + 0.5) / SIZE


def blade_outline():
    # The upper flanks are a little fuller. The truncated base is the handle joint.
    angle = np.linspace(math.radians(165.6), math.radians(-165.6), SEGMENTS)
    cos = np.cos(angle)
    x = np.sin(angle) * (1 + 0.105 * cos)
    x *= 0.075 / max(x)
    z = NECK_Z + (cos - cos[0]) / (1 - cos[0]) * (TIP_Z - NECK_Z)
    return [Vector(p) for p in zip(x, z)]


def inset_blade(outline):
    offsets = []
    for i, a in enumerate(outline):
        b = outline[(i + 1) % len(outline)]
        edge = (b - a).normalized()
        offsets.append(Vector((-edge.y, edge.x)))
    inset = []
    for i, p in enumerate(outline):
        a, b = offsets[i - 1], offsets[i]
        # Keep the throat at the same Z so all four rings meet one handle opening.
        if i in (0, len(outline) - 1):
            flank = b if i == 0 else a
            inset.append(p + Vector((INSET / flank.x, 0)))
        else:
            inset.append(p + (a + b) * (INSET / (1 + a.dot(b))))
    return inset


def handle_section(z, width, thickness, chamfer):
    x, y = width / 2, thickness / 2
    c = chamfer
    return [(u, v, z) for u, v in [(x-c, -y), (-x+c, -y), (-x, -y+c), (-x, y-c),
                                   (-x+c, y), (x-c, y), (x, y-c), (x, -y+c)]]


def build_bat():
    points, faces, coords, smooth = [], [], [], []

    def ring(positions):
        start = len(points)
        points.extend(positions)
        return list(range(start, len(points)))

    def face(indices, texcoords, shade=False):
        faces.append(indices)
        coords.append(texcoords)
        smooth.append(shade)

    def stripe(a, b, region, us, v0, v1):
        for i in range(len(us) - 1):
            j = (i + 1) % len(a)
            face((a[i], b[i], b[j], a[j]),
                 [uv(region, us[i], v0), uv(region, us[i], v1),
                  uv(region, us[i + 1], v1), uv(region, us[i + 1], v0)], True)

    outline = blade_outline()
    inset = inset_blade(outline)
    outer_u = [0.0]
    for a, b in zip(outline, outline[1:]):
        outer_u.append(outer_u[-1] + (b - a).length)
    outer_u = [n / outer_u[-1] for n in outer_u]
    blade = [ring([(p.x, y, p.y) for p in contour])
             for contour, y in [(inset, -0.005), (outline, -0.003), (outline, 0.003), (inset, 0.005)]]
    for indices, region in [(blade[0], "red"), (blade[3][::-1], "black")]:
        face(indices, [uv(region, (points[i][0] + 0.075) / 0.150, (points[i][2] - NECK_Z) / (TIP_Z - NECK_Z))
                       for i in indices])
    for a, b, region in zip(blade, blade[1:], ("red_rim", "blade_wood", "black_rim")):
        stripe(a, b, region, outer_u, 0, 1)

    red, wood_red, wood_black, black = blade
    throat = [red[0], red[-1], wood_red[-1], wood_black[-1],
              black[-1], black[0], wood_black[0], wood_red[0]]
    grip = [throat, *(ring(handle_section(*section)) for section in GRIP_RINGS)]
    section = [Vector(p) for p in handle_section(0, 0.033, 0.023, 0.003)]
    distances = [0.0]
    for i, point in enumerate(section):
        distances.append(distances[-1] + (section[(i + 1) % 8] - point).length)
    grip_u = [d / distances[-1] for d in distances]
    for a, b in zip(grip, grip[1:]):
        v0, v1 = ((points[r[0]][2] - BUTT_Z) / (NECK_Z - BUTT_Z) for r in (a, b))
        stripe(a, b, "grip", grip_u, v0, v1)
    face(grip[-1], [uv("butt", (points[i][0] + 0.0172) / 0.0344, (points[i][1] + 0.0108) / 0.0216)
                    for i in grip[-1]])

    mesh = bpy.data.meshes.new(MESH_NAME)
    mesh.from_pydata(points, [], faces)
    mesh.update()
    uv_layer = mesh.uv_layers.new(name="BatAtlas")
    for polygon, uvs, shade in zip(mesh.polygons, coords, smooth):
        polygon.use_smooth = shade
        for loop, value in zip(polygon.loop_indices, uvs):
            uv_layer.uv[loop].vector = value

    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bm.verts.ensure_lookup_table()
    for loop in blade[1:3]:
        for a, b in zip(loop, loop[1:]):
            bm.edges.get((bm.verts[a], bm.verts[b])).smooth = False
    bmesh.ops.triangulate(bm, faces=list(bm.faces))
    bm.to_mesh(mesh)
    bm.free()

    atlas = make_atlas(grip_u)
    material = bpy.data.materials.new("Bat")
    material.diffuse_color = (0.65, 0.055, 0.075, 1)
    shader = material.node_tree.nodes.get("Principled BSDF")
    shader.inputs["Roughness"].default_value = 0.58
    shader.inputs["Specular IOR Level"].default_value = 0.28
    texture = material.node_tree.nodes.new("ShaderNodeTexImage")
    texture.image = atlas
    texture.extension = "EXTEND"
    texture.location = (-300, 240)
    material.node_tree.nodes.active = texture
    material.node_tree.links.new(texture.outputs["Color"], shader.inputs["Base Color"])
    mesh.materials.append(material)

    scene = bpy.context.scene
    item = bpy.data.objects.new(MESH_NAME, mesh)
    root = bpy.data.objects.new(NAME, None)
    root.empty_display_size = 0.012
    scene.collection.objects.link(root)
    scene.collection.objects.link(item)
    item.parent = root
    return root, item


def reset_scene():
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0


def check_uv_overlap(mesh):
    """Test interior intersection by separating axes, allowing shared triangle edges."""
    pixels = mesh.uv_layers.active.uv
    records = []
    for face in mesh.polygons:
        pts = [Vector(pixels[i].vector) for i in face.loop_indices]
        axes = [Vector((-(b - a).y, (b - a).x)).normalized()
                for a, b in zip(pts, pts[1:] + pts[:1])]
        bounds = tuple((min(p[i] for p in pts), max(p[i] for p in pts)) for i in range(2))
        records.append((pts, axes, bounds))
    for i, (a, a_axes, a_box) in enumerate(records):
        for b, b_axes, b_box in records[i + 1:]:
            if any(min(u[1], v[1]) - max(u[0], v[0]) <= 1e-7 for u, v in zip(a_box, b_box)):
                continue
            for axis in a_axes + b_axes:
                pa, pb = [p.dot(axis) for p in a], [p.dot(axis) for p in b]
                if min(max(pa), max(pb)) - max(min(pa), min(pb)) <= 1e-7:
                    break
            else:
                raise AssertionError(f"Overlapping UV triangle near {tuple(a[0])}")


def measure(item):
    mesh = item.data
    pts = [item.matrix_world @ v.co for v in mesh.vertices]
    lo = [min(p[i] for p in pts) for i in range(3)]
    hi = [max(p[i] for p in pts) for i in range(3)]
    blade = [p for p in pts if p.z >= NECK_Z - 1e-6]
    rubber_normal = {}
    for region in ("red", "black"):
        x0, y0, x1, y1 = RECTS[region]
        polygons = [f for f in mesh.polygons if all(
            (x0 + 0.49) / SIZE <= mesh.uv_layers.active.uv[i].vector.x <= (x1 + 0.51) / SIZE
            and (y0 + 0.49) / SIZE <= mesh.uv_layers.active.uv[i].vector.y <= (y1 + 0.51) / SIZE
            for i in f.loop_indices)]
        assert len(polygons) == SEGMENTS - 2
        normals = [item.matrix_world.to_3x3() @ f.normal for f in polygons]
        rubber_normal[region] = list(normals[0])
        expected = Vector((0, -1 if region == "red" else 1, 0))
        assert all((n - expected).length < 1e-5 for n in normals)
    values = dict(vertices=len(pts), triangles=len(mesh.polygons), materials=[m.name for m in mesh.materials],
                  bounds_min_m=lo, bounds_max_m=hi, dimensions_m=[b - a for a, b in zip(lo, hi)],
                  blade_length_m=max(p.z for p in blade) - min(p.z for p in blade),
                  blade_thickness_m=max(p.y for p in blade) - min(p.y for p in blade),
                  handle_span_m=NECK_Z - lo[2], blade_centre_z_m=(NECK_Z + hi[2]) / 2,
                  rubber_normals=rubber_normal)
    assert len(mesh.polygons) <= 300 and all(len(f.vertices) == 3 for f in mesh.polygons)
    assert values["materials"] == ["Bat"]
    assert np.allclose(values["dimensions_m"], (0.150, 0.025, 0.255), atol=1e-5)
    assert abs(lo[2] + NECK_Z) < 1e-6
    assert abs(values["blade_length_m"] - 0.158) < 1e-5 and abs(values["blade_thickness_m"] - 0.010) < 1e-5
    check_uv_overlap(mesh)
    print("BAT_METRICS " + json.dumps(values), flush=True)


def qa(item):
    sys.path.insert(0, str(QA_HELPERS))
    import qa_check
    report = qa_check.run(objects=[item.name], profile="game")
    print("BAT_QA " + json.dumps(report), flush=True)
    topology = report["objects"][item.name]
    assert report["pass"] and topology["boundary_edges"] == 0 and topology["islands"] == 1
    assert topology["uv_oob_pct"] == 0
    assert all("not resting on ground plane" in w for w in report["warnings"])


def export(root, item):
    bpy.context.view_layer.objects.active = root
    root.select_set(True)
    item.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(FBX), use_selection=True, object_types={"EMPTY", "MESH"},
                            global_scale=1, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
                            axis_forward="-Z", axis_up="Y", bake_space_transform=False, mesh_smooth_type="FACE",
                            add_leaf_bones=False, bake_anim=False, path_mode="RELATIVE")


def area(scene, name, location, aim, power, size, colour):
    data = bpy.data.lights.new(name, "AREA")
    data.size = size
    data.energy = power
    data.color = colour
    light = bpy.data.objects.new(name, data)
    scene.collection.objects.link(light)
    light.location = location
    light.rotation_euler = (Vector(aim) - light.location).to_track_quat("-Z", "Y").to_euler()
    return light


def studio(scene):
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 16
    scene.cycles.use_denoising = True
    scene.render.threads_mode = "FIXED"
    scene.render.threads = 4
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"
    scene.view_settings.view_transform = "AgX"
    scene.view_settings.look = "AgX - Medium High Contrast"
    scene.world = bpy.data.worlds.new("Review world")
    nodes = scene.world.node_tree.nodes
    links = scene.world.node_tree.links
    environment = nodes.get("Background")
    environment.inputs["Color"].default_value = (0.44, 0.48, 0.54, 1)
    environment.inputs["Strength"].default_value = 0.42
    backdrop = nodes.new("ShaderNodeBackground")
    backdrop.inputs["Color"].default_value = (0.095, 0.116, 0.143, 1)
    rays = nodes.new("ShaderNodeLightPath")
    mix = nodes.new("ShaderNodeMixShader")
    links.new(rays.outputs["Is Camera Ray"], mix.inputs[0])
    links.new(environment.outputs[0], mix.inputs[1])
    links.new(backdrop.outputs[0], mix.inputs[2])
    links.new(mix.outputs[0], nodes.get("World Output").inputs["Surface"])
    data = bpy.data.cameras.new("Review lens")
    camera = bpy.data.objects.new("Review camera", data)
    scene.collection.objects.link(camera)
    scene.camera = camera
    camera.data.clip_start = 0.002
    return camera


def capture(scene, camera, name, aim, offset, resolution, lens, ortho=False):
    offset = Vector(offset)
    camera.location = Vector(aim) + offset
    camera.rotation_euler = (-offset).to_track_quat("-Z", "Y").to_euler()
    if ortho:
        camera.data.type = "ORTHO"
        camera.data.ortho_scale = lens
    else:
        camera.data.type = "PERSP"
        camera.data.lens = lens
    scene.render.resolution_x, scene.render.resolution_y = resolution
    scene.render.filepath = str(REVIEW / f"{name}.png")
    bpy.ops.render.render(write_still=True)


def table_pose(root, item):
    # Rest on both the flared grip and the black rubber at the blade tip.
    pts = [v.co for v in item.data.vertices]
    lo, hi = 0.0, math.radians(5)
    for _ in range(24):
        tilt = (lo + hi) / 2
        rotation = Matrix.Rotation(-math.pi / 2 - tilt, 3, "X")
        grip_z = min((rotation @ p).z for p in pts if p.z <= 0)
        blade_z = min((rotation @ p).z for p in pts if p.z > 0.15)
        if blade_z > grip_z:
            lo = tilt
        else:
            hi = tilt
    yaw = Matrix.Rotation(math.radians(26), 3, "Z")
    root.rotation_euler = (yaw @ rotation).to_euler()
    root.location = (1.01, -0.48, TOP_Z - min((rotation @ p).z for p in pts) + 0.00015)


def review(root, item, views):
    scene = bpy.context.scene
    camera = studio(scene)
    if any(name in STUDIO_VIEWS for name in views):
        studio_shots(scene, camera, views)
    if any(name in TABLE_VIEWS for name in views):
        table_shots(scene, camera, root, item, views)


def studio_shots(scene, camera, views):
    aim = (0, 0, 0.078)
    lights = [
        area(scene, "Front key", (-0.26, -0.37, 0.41), aim, 9, 0.32, (1.0, 0.92, 0.85)),
        area(scene, "Reverse key", (0.31, 0.37, 0.32), aim, 11, 0.28, (0.86, 0.93, 1.0)),
        area(scene, "Edge fill", (0.43, -0.09, 0.14), aim, 3.5, 0.25, (1.0, 0.97, 0.90)),
    ]
    for name, offset in STUDIO_VIEWS.items():
        if name in views:
            capture(scene, camera, name, aim, offset, (640, 800), 0.313, ortho=True)
    for light in lights:
        bpy.data.objects.remove(light, do_unlink=True)


def table_shots(scene, camera, root, item, views):
    _, table = build_table("Review club table", 2.74, 1.525, "club")
    for obj in table:
        if obj.data.materials[0].name == "TableTop":
            shader = obj.data.materials[0].node_tree.nodes.get("Principled BSDF")
            shader.inputs["Base Color"].default_value = (0.022, 0.072, 0.16, 1)
    ball = Builder()
    ball.sphere("Ball", (0.91, -0.59, TOP_Z + 0.020), 0.020, subdiv=4)
    _, (ball_mesh,) = ball.finish("Review 40 mm ball")
    ball_shader = ball_mesh.data.materials[0].node_tree.nodes.get("Principled BSDF")
    ball_shader.inputs["Base Color"].default_value = (0.88, 0.86, 0.81, 1)
    ball_shader.inputs["Roughness"].default_value = 0.72
    for polygon in ball_mesh.data.polygons:
        polygon.use_smooth = True

    ground = bpy.data.meshes.new("Review floor")
    ground.from_pydata([(-100, -100, -0.002), (100, -100, -0.002),
                        (100, 100, -0.002), (-100, 100, -0.002)], [], [(0, 1, 2, 3)])
    floor = bpy.data.objects.new("Review floor", ground)
    scene.collection.objects.link(floor)
    ground.materials.append(bpy.data.materials.new("Neutral review floor"))
    shader = ground.materials[0].node_tree.nodes.get("Principled BSDF")
    shader.inputs["Base Color"].default_value = (0.26, 0.24, 0.21, 1)
    shader.inputs["Roughness"].default_value = 0.85

    table_pose(root, item)
    area(scene, "Table key", (0.1, -2.0, 3.5), (0, 0, 0.65), 330, 2.6, (1, 0.94, 0.86))
    area(scene, "Table fill", (-1.9, 1.6, 4.0), (0, 0, 0.7), 240, 2.8, (0.85, 0.93, 1))
    direction = Vector((0.74, -1, math.hypot(0.74, 1))).normalized()
    if "table_1m" in views:
        capture(scene, camera, "table_1m", (0.96, -0.46, 0.775), direction, (1080, 780), 53)
    if "table_5m" in views:
        capture(scene, camera, "table_5m", (0.08, 0, 0.53), direction * 5, (1280, 900), 41)


def run(build_only):
    reset_scene()
    for path in (FBX.parent, ATLAS.parent, REVIEW):
        path.mkdir(parents=True, exist_ok=True)
    root, item = build_bat()
    bpy.context.view_layer.update()
    measure(item)
    qa(item)
    export(root, item)
    item.select_set(True)
    root.select_set(False)
    bpy.context.view_layer.objects.active = item
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == "VIEW_3D":
                space = area.spaces.active
                space.shading.color_type = "TEXTURE"
                space.region_3d.view_location = (0, 0, 0.078)
                space.region_3d.view_distance = 0.47
                space.region_3d.view_rotation = Vector((-0.15, 1, -0.18)).to_track_quat("-Z", "Y")
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(BASE / f"{NAME}.blend"))
    if not build_only:
        review(root, item, (*STUDIO_VIEWS, *TABLE_VIEWS))


def verify_export():
    reset_scene()
    bpy.ops.import_scene.fbx(filepath=str(FBX))
    bpy.context.view_layer.update()
    root = bpy.data.objects[NAME]
    item = bpy.data.objects[MESH_NAME]
    assert set(bpy.context.scene.objects) == {root, item}
    assert root.type == "EMPTY" and root.parent is None and item.type == "MESH" and item.parent == root
    for obj in (root, item):
        assert obj.matrix_world.translation.length < 1e-6
        assert all(abs(n - 1) < 1e-5 for n in obj.scale)
    measure(item)
    texture = next(n.image for n in item.data.materials[0].node_tree.nodes if n.type == "TEX_IMAGE")
    assert tuple(texture.size) == (128, 128) and texture.colorspace_settings.name == "sRGB"
    assert Path(bpy.path.abspath(texture.filepath)).resolve() == ATLAS
    qa(item)
    print("BAT_FBX_READBACK passed: hierarchy, geometry, material, relative atlas, metre dimensions, origin and orientation",
          flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--verify-export", action="store_true")
    mode.add_argument("--build-only", action="store_true")
    mode.add_argument("--review", nargs="+", choices=(*STUDIO_VIEWS, *TABLE_VIEWS))
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    if args.verify_export:
        verify_export()
    elif args.review:
        REVIEW.mkdir(parents=True, exist_ok=True)
        review(bpy.data.objects[NAME], bpy.data.objects[MESH_NAME], args.review)
    else:
        run(args.build_only)
