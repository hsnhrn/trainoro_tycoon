"""Render site reviews from Sites.blend. Run serially in Blender background mode.

  blender -b Sites.blend --python-exit-code 1 -P render_reviews.py -- all
  blender -b Sites.blend --python-exit-code 1 -P render_reviews.py -- models
  blender -b Sites.blend --python-exit-code 1 -P render_reviews.py -- streets
  blender -b Sites.blend --python-exit-code 1 -P render_reviews.py -- art008
"""
import argparse
from dataclasses import dataclass
import json
import math
from pathlib import Path
import sys

import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from build_sites import BASE, SPEC, shade_texture, srgb_linear

REVIEW = BASE / "review"
MANIFEST = json.loads((BASE / "textures/texture_manifest.json").read_text())
THEMES = {
    # Pane width, spacing, lower and upper Z, painted interior wall, dado, metal trim.
    "WillowGreen": (1.3, 3.3, 1.3, 3.1, (0.90, 0.87, 0.77), (0.38, 0.25, 0.15), (0.29, 0.23, 0.17)),
    "Millbrook": (2.4, 3.0, 4.6, 6.2, (0.80, 0.71, 0.58), (0.13, 0.27, 0.20), (0.30, 0.34, 0.32)),
    "Kingsmead": (3.4, 3.7, 1.2, 5.8, (0.94, 0.94, 0.93), (0.42, 0.56, 0.66), (0.30, 0.45, 0.60)),
    "Ashford": (0.7, 3.0, 1.6, 6.1, (0.70, 0.70, 0.68), (0.14, 0.18, 0.32), (0.31, 0.34, 0.38)),
    "Central": (2.0, 3.4, 2.2, 6.0, (0.46, 0.24, 0.18), (0.12, 0.12, 0.13), (0.19, 0.24, 0.25)),
}
CONTEXT = ("Tree_Deciduous_A", "Tree_Deciduous_B", "Hedge_2m", "Car_Saloon", "Car_Hatchback",
           "Bench_Outdoor", "LampPost", "BikeRack")


@dataclass(frozen=True)
class HallSpec:
    size: tuple
    windows: tuple
    wall: tuple
    dado: tuple
    trim: tuple
    pitched: bool = False


# SiteSpecs and ThemeFor in SiteBuilder.cs. Windows are sill, head, pane width and gap.
HALLS = {
    "WillowChapel": HallSpec((14, 10, 5.5), (1.6, -0.6, 0.9, 1.7), (.78, .84, .74), (.24, .30, .22), (.90, .88, .82), True),
    "MillbrookDrill": HallSpec((14, 10, 6.5), (2.4, -1.2, 1.6, 1), (.92, .88, .78), (.42, .12, .14), (.42, .12, .14), True),
    "KingsmeadArena": HallSpec((30, 18, 8), (2, -0.8, 4.2, 0.4), (.95, .96, .96), (.10, .45, .48), (.10, .45, .48)),
    "AshfordHall": HallSpec((30, 18, 7.5), (-2.3, -0.6, 3, 1), (.86, .86, .84), (.38, .10, .14), (.38, .10, .14)),
    "CentralTramShed": HallSpec((22, 14, 8), (1.2, -1, 1.7, 1.3), (.90, .90, .88), (.16, .24, .30), (.16, .24, .30), True),
    "WillowGreen": HallSpec((22, 14, 6), (1.3, 3.1, 1.3, 2), (.90, .87, .77), (.38, .25, .15), (.32, .22, .14), True),
    "Millbrook": HallSpec((22, 14, 7), (-2.4, -0.8, 2.4, 0.6), (.80, .71, .58), (.13, .27, .20), (.82, .79, .72)),
    "Kingsmead": HallSpec((22, 14, 7.5), (1.2, -1.2, 3.4, 0.3), (.94, .94, .93), (.42, .56, .66), (.30, .45, .60)),
    "Ashford": HallSpec((22, 14, 7), (1.6, -0.9, 0.7, 2.3), (.70, .70, .68), (.14, .18, .32), (.85, .65, .15)),
    "Central": HallSpec((30, 18, 8.5), (2.2, -1, 2, 1.4), (.46, .24, .18), (.12, .12, .13), (.15, .16, .17)),
}
LOCAL_PAIRS = {
    "WillowChapel": "WillowGreen",
    "MillbrookDrill": "Millbrook",
    "KingsmeadArena": "Kingsmead",
    "AshfordHall": "Ashford",
    "CentralTramShed": "Central",
}


def mat(name, rgb, roughness=0.76, metal=0):
    material = bpy.data.materials.get(name)
    if material:
        return material
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    shader = material.node_tree.nodes.get("Principled BSDF")
    colour = (*[srgb_linear(v) for v in rgb], 1)
    material.diffuse_color = colour
    shader.inputs["Base Color"].default_value = colour
    shader.inputs["Roughness"].default_value = roughness
    shader.inputs["Metallic"].default_value = metal
    return material


def tile(name, texture=None):
    existing = bpy.data.materials.get(name)
    if existing:
        return existing
    material = mat(name, (0.6, 0.6, 0.6), 0.38 if "Window" in name or "Glass" in name else 0.77)
    shade_texture(material, MANIFEST[texture or f"T_{name}"], packed=False)
    return material


def art005_surface(name):
    """Reuse the project's approved ART-005 asphalt/turf surface in context only."""
    material = mat(f"Context_{name}", (0.45, 0.45, 0.45))
    if not any(node.type == "TEX_IMAGE" for node in material.node_tree.nodes):
        entry = {"file": f"T_{name}.png", "unity_texture_scale": [0.25, 0.25]}
        location = BASE.parent / "Environment/textures" / entry["file"]
        entry["file"] = str(location)
        shade_texture(material, entry, packed=False)
    return material


def new_stage(name, street):
    scene = bpy.data.scenes.new(name)
    scene.unit_settings.system = "METRIC"
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 20 if street else 14
    scene.cycles.use_denoising = True
    scene.render.threads_mode = "FIXED"
    scene.render.threads = 4
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"
    scene.render.image_settings.compression = 30
    scene.render.resolution_x = 1120 if street else 560
    scene.render.resolution_y = 840 if street else 480
    scene.view_settings.view_transform = "AgX"
    scene.view_settings.look = "AgX - Medium High Contrast"
    scene.view_settings.exposure = 0.50 if street else 0.48
    world = bpy.data.worlds.new(f"{name} sky")
    world.use_nodes = True
    background = world.node_tree.nodes.get("Background")
    background.inputs["Color"].default_value = (0.59, 0.72, 0.90, 1)
    background.inputs["Strength"].default_value = 0.42 if street else 0.57
    scene.world = world
    camera = bpy.data.objects.new(f"{name} camera", bpy.data.cameras.new(f"{name} camera"))
    scene.collection.objects.link(camera)
    camera.data.type = "ORTHO"
    scene.camera = camera
    sun = bpy.data.lights.new(f"{name} sun", "SUN")
    sun.energy, sun.angle = (2.05 if street else 1.75), math.radians(9)
    sun.color = (1.0, 0.91, 0.81)
    obj = bpy.data.objects.new(sun.name, sun)
    scene.collection.objects.link(obj)
    obj.rotation_euler = Vector((-0.57, 0.42, -0.91)).to_track_quat("-Z", "Y").to_euler()
    return scene


def camera(scene, target, offset, scale):
    obj = scene.camera
    obj.location = Vector(target) + Vector(offset)
    obj.rotation_euler = (-Vector(offset)).to_track_quat("-Z", "Y").to_euler()
    obj.data.ortho_scale = scale


def clear_stage(scene):
    for obj in list(scene.objects):
        if len(obj.users_collection) == 1:
            bpy.data.objects.remove(obj, do_unlink=True)
    bpy.data.scenes.remove(scene)
    for mesh in list(bpy.data.meshes):
        if mesh.users == 0:
            bpy.data.meshes.remove(mesh)


def mesh(stage, name, material, points, faces, uvs=None):
    data = bpy.data.meshes.new(name)
    data.from_pydata(points, [], faces)
    data.update()
    uv = data.uv_layers.new(name="MetreUV")
    for poly in data.polygons:
        if uvs:
            coords = uvs[poly.index]
        else:
            axis = max(range(3), key=lambda i: abs(poly.normal[i]))
            a, b = [(1, 2), (0, 2), (0, 1)][axis]
            coords = [(points[i][a], points[i][b]) for i in poly.vertices]
        for index, value in zip(poly.loop_indices, coords):
            uv.uv[index].vector = value
    obj = bpy.data.objects.new(name, data)
    data.materials.append(material)
    stage.collection.objects.link(obj)
    return obj


def box(stage, name, material, x, y, z, w, d, h):
    a, b, c, e = x - w / 2, x + w / 2, y - d / 2, y + d / 2
    points = [(a, c, z), (b, c, z), (b, e, z), (a, e, z),
              (a, c, z + h), (b, c, z + h), (b, e, z + h), (a, e, z + h)]
    faces = [(3, 2, 1, 0), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (4, 5, 6, 7)]
    return mesh(stage, name, material, points, faces)


def patch(stage, name, material, x, y, w, d, z=0.015):
    return mesh(stage, name, material, [(x-w/2, y-d/2, z), (x+w/2, y-d/2, z),
                                        (x+w/2, y+d/2, z), (x-w/2, y+d/2, z)], [(0, 1, 2, 3)])


def pane(stage, name, material, x, y, z1, z2, width, along_y=False, band=False):
    a, b = -width / 2, width / 2
    if along_y:
        points = [(x, y+a, z1), (x, y+b, z1), (x, y+b, z2), (x, y+a, z2)]
    else:
        points = [(x+a, y, z1), (x+b, y, z1), (x+b, y, z2), (x+a, y, z2)]
    extent = width if band else 1
    end = 1.5 if band else 1
    return mesh(stage, name, material, points, [(0, 1, 2, 3)],
                [[(0, 0), (extent, 0), (extent, end), (0, end)]])


def place(stage, originals, name, x, y, z=0, angle=0, scale=1, swaps=None):
    source = originals[name]
    root = bpy.data.objects.new(name, None)
    root.location, root.rotation_euler.z = (x, y, z), math.radians(angle)
    root.scale = (scale, scale, scale)
    stage.collection.objects.link(root)
    for part in source.children:
        copy = part.copy()
        copy.parent = root
        stage.collection.objects.link(copy)
        original_material = part.material_slots[0].material.name
        if swaps and original_material in swaps:
            copy.material_slots[0].link = "OBJECT"
            copy.material_slots[0].material = swaps[original_material]
    return root


def capture(stage, path):
    stage.render.filepath = str(path)
    bpy.ops.render.render(write_still=True, scene=stage.name)


def model_reviews(originals, names):
    for name in names:
        stage = new_stage(f"Review {name}", False)
        plate = mat("Review backdrop", (0.48, 0.50, 0.51))
        box(stage, "Ground", plate, 0, 0, -0.11, 150, 150, 0.10)
        swaps = {"Land_BrickRed": tile("Land_Render")} if name == "Farmhouse" else None
        place(stage, originals, name, 0, 0, swaps=swaps)
        width, depth, eave, rise, _, _ = SPEC[name]
        height = eave + rise
        centre = (0, 0, height * 0.47)
        for label, direction, size in [
            ("front", (0, -15, 2.6), max(width, height * 1.15)),
            ("side", (15, 0, 2.9), max(depth, height * 1.15)),
            ("three_quarter", (13, -17, 10.4), max(math.hypot(width, depth) * 0.85, height * 1.25, width)),
        ]:
            camera(stage, centre, direction, size * 1.33)
            capture(stage, REVIEW / f"{name}_{label}.png")
        clear_stage(stage)


def village_roof(stage, roof, wall):
    x0, x1, rear, ridge = -11.2, 11.2, 7.28, 0.15
    front = -0.40
    top = 9.95
    for ya, yb, za, zb in [(rear, ridge, 7.0, top), (ridge, front, top, 9.72)]:
        length = math.hypot(yb - ya, zb - za)
        points = [(x0, ya, za), (x1, ya, za), (x1, yb, zb), (x0, yb, zb)]
        mesh(stage, "Tiled roof slope", roof, points, [(3, 2, 1, 0)], [[(0, length), (22.4, length), (22.4, 0), (0, 0)]])
    for edge in (-11, 11):
        points = [(edge, rear, 7.01), (edge, ridge, top - 0.04), (edge, front, 9.67), (edge, front, 7.01)]
        mesh(stage, "Gable", wall, points, [(0, 1, 2, 3)])
    fascia = mat("Village painted bargeboards", (0.23, 0.17, 0.11))
    box(stage, "Rear fascia", fascia, 0, rear - 0.035, 6.87, 22.42, 0.11, 0.16)
    box(stage, "Cut roof fascia", fascia, 0, front + 0.025, 9.61, 22.42, 0.08, 0.12)


def table(stage, x, y):
    top = mat("Review table blue", (0.15, 0.27, 0.43), 0.44)
    frame = mat("Review table steel", (0.16, 0.19, 0.22))
    net = mat("Review table net", (0.31, 0.37, 0.42))
    box(stage, "Table feet", frame, x, y, 0.05, 0.10, 1.11, 0.061)
    for dx in (-0.84, 0.84):
        box(stage, "Table support", frame, x + dx, y, 0.11, 0.105, 0.91, 0.65)
    box(stage, "Table top", top, x, y, 0.754, 2.74, 1.525, 0.047)
    box(stage, "Net", net, x, y, 0.80, 0.025, 1.56, 0.15)


def hall(stage, theme, originals):
    width, step, low, high, paint, dado, trim = THEMES[theme]
    façade = tile(f"Site_{theme}_Facade")
    roof = tile(f"Site_{theme}_Roof")
    floor = tile(f"Site_{theme}_Floor")
    upper = tile("Land_Render") if theme == "WillowGreen" else façade
    interior = mat(f"{theme} interior", paint)
    skirt = mat(f"{theme} dado", dado)
    metal = mat(f"{theme} trim", trim, 0.51, 0.15)
    glass = tile("Site_WindowFrame")
    ground = tile("Land_Paving")
    patch(stage, "Hall forecourt", ground, 0, -9.27, 24.7, 4.4, 0.026)
    box(stage, "Playing floor", floor, 0, 0, -0.13, 22.0, 14.0, 0.19)
    # Front parapet and near-right wall are cut to expose the hall floor.
    for title, x, y, w, d, height in [
        ("front", 0, -6.86, 22.0, 0.28, 0.82), ("west", -10.86, 0.14, 0.28, 13.72, 7.0),
        ("rear", 0, 6.86, 21.44, 0.28, 7.0), ("east cut", 10.86, -4.72, 0.28, 4.0, 0.96),
        ("east", 10.86, 2.14, 0.28, 9.72, 7.0),
    ]:
        wall_height = min(height, 2.0) if theme == "WillowGreen" else height
        # The decorative tile is registered at ground level. Upper render has no repeated plinth.
        box(stage, f"{title} facade", façade, x, y, 0, w, d, wall_height)
        if height > wall_height:
            box(stage, f"{title} upper render", upper, x, y, wall_height, w, d, height - wall_height)
        if d < w:
            inside = y + (d / 2 if y < 0 else -d / 2)
            offset = 0.016 if y < 0 else -0.016
            box(stage, f"{title} lining", interior, x, inside + offset, 0.06, w - 0.05, 0.032, height - 0.071)
            box(stage, f"{title} dado", skirt, x, inside + offset * 2.4, 0.06, w - 0.06, 0.016, min(height - 0.08, 1.04))
        else:
            inside = x + (w / 2 if x < 0 else -w / 2)
            offset = 0.016 if x < 0 else -0.016
            box(stage, f"{title} lining", interior, inside + offset, y, 0.06, 0.032, d - 0.06, height - 0.071)
            box(stage, f"{title} dado", skirt, inside + offset * 2.4, y, 0.06, 0.016, d - 0.08, min(height - 0.08, 1.04))
        if height < 2:
            box(stage, f"{title} cut capping", metal, x, y, height, w + 0.014, d + 0.014, 0.045)
    for x in (-7.5, -4.5, -1.5, 1.5, 4.5, 7.5):
        pane(stage, "Back clerestory", glass, x, 6.686, low, high, min(width, 2.78))
    for k in range(4):
        y = -4.46 + k * step
        pane(stage, "West hall window", glass, -10.686, y, low, high, width, along_y=True)
    for y in (0.08, 3.94):
        pane(stage, "Exterior hall glazing", glass, 11.012, y, low, high, width, along_y=True)
        box(stage, "Exterior window sill", metal, 11.054, y, low - 0.065, 0.17, width + 0.055, 0.065)
    if theme == "WillowGreen":
        village_roof(stage, roof, upper)
    else:
        box(stage, "Flat roof sample", roof, 0, 4.44, 6.94, 22.12, 5.13, 0.22)
        box(stage, "Cut roof flashing", metal, 0, 1.88, 6.97, 22.22, 0.10, 0.21)
        box(stage, "Rear parapet", façade, 0, 6.89, 7.11, 22.16, 0.26, 0.33)
        box(stage, "Parapet coping", metal, 0, 6.89, 7.44, 22.24, 0.35, 0.055)
        place(stage, originals, "RoofUnits", 5.8, 4.75, 7.16, 3)
    # A shallow external entrance on the surviving street-facing hall corner.
    entry_glass = tile("Site_WindowFrame")
    box(stage, "Entrance return", upper, 11.57, -1.0, 0.03, 1.35, 2.7, 2.63)
    pane(stage, "Entrance doors", entry_glass, 11.57, -2.37, 0.19, 2.42, 1.12)
    box(stage, "Entrance canopy", metal, 11.58, -1.58, 2.66, 1.86, 3.3, 0.13)
    for x, y in [(-6.3, -2.82), (0.05, -2.82), (6.2, -2.82), (-3.15, 2.0), (3.2, 2.0)]:
        table(stage, x, y)


def art008_hall(stage, theme):
    spec = HALLS[theme]
    width, depth, height = spec.size
    hx, hy = width / 2, depth / 2
    plinth = theme == "WillowGreen"
    facade = tile(f"Site_{theme}_Facade{'Plinth' if plinth else ''}")
    upper = tile("Land_Render") if plinth else facade
    roof = tile(f"Site_{theme}_Roof")
    floor = tile(f"Site_{theme}_Floor")
    glass = tile("Site_WindowFrame")
    lining = mat(f"{theme} painted wall", spec.wall)
    dado = mat(f"{theme} wainscot", spec.dado)
    trim = mat(f"{theme} painted trim", spec.trim, 0.6)
    patch(stage, "Paved forecourt", tile("Land_Paving"), 0, 0, width + 4, depth + 4, 0.021)
    box(stage, "Playing floor", floor, 0, 0, 0, width, depth, 0.065)

    def wall(name, start, end, top, along_y, positive):
        fixed = (hx if along_y else hy) * (1 if positive else -1)
        inward = -1 if positive else 1
        length = end - start

        def part(label, material, offset, z, thickness, h):
            centre = (start + end) / 2
            across = fixed + offset * inward
            x, y, w, d = (across, centre, thickness, length) if along_y else (centre, across, length, thickness)
            box(stage, f"{name} {label}", material, x, y, z, w, d, h)

        base = min(top, 2) if plinth else top
        part("façade", facade, 0, 0, 0.23, base)
        if top > base:
            part("upper render", upper, 0, base, 0.23, top - base)
        part("interior", lining, 0.123, 0.065, 0.02, top - 0.065)
        part("dado", dado, 0.137, 0.065, 0.014, min(1.02, top - 0.065))
        if top < height:
            part("cut coping", trim, 0, top, 0.29, 0.048)

    low, high, pane_width, gap = spec.windows
    low = low if low >= 0 else height + low
    high = high if high >= 0 else height + high
    count = max(1, math.floor((width - 2 + gap) / (pane_width + gap)))
    row_width = count * pane_width + (count - 1) * gap
    first = -row_width / 2 + pane_width / 2
    full_bays = max(2, count // 3)
    cut_x = first + (full_bays - 1) * (pane_width + gap) + (pane_width + gap) / 2
    cut_y = -0.07 * depth
    wall("Front window bays", -hx, cut_x, height, False, False)
    wall("Front cut", cut_x, hx, 0.60, False, False)
    wall("Rear wall", -hx, hx, height, False, True)
    wall("Far end", -hy, hy, height, True, False)
    wall("Near end", cut_y, hy, height, True, True)
    wall("Near end cut", -hy, cut_y, 0.78, True, True)

    def window(x, y):
        pane(stage, "Glazing and frame", glass, x, y, low, high, pane_width)
        box(stage, "Window sill", trim, x, y, low - 0.052, pane_width + 0.05, 0.12, 0.052)

    for i in range(count):
        x = first + i * (pane_width + gap)
        window(x, hy - 0.147)
        window(x, hy + 0.131)
        if i < full_bays:
            window(x, -hy + 0.147)
            window(x, -hy - 0.131)

    overhang = 0.28
    if spec.pitched:
        eave = hy + overhang
        rise = depth * 0.32
        ridge = height + rise
        end = hx + overhang
        # Retain the rear slope and a short return across the ridge. Measure V
        # along each slope from the ridge to align the tram shed texture.
        for y in (eave, -depth * 0.095):
            z = ridge - rise * abs(y) / eave
            slope = math.hypot(y, ridge - z)
            bands = [(0, 0), (slope, slope)]
            if theme == "CentralTramShed":
                # The tile's V=0 strip is a ridge detail. Mirror only the slate
                # interval farther downhill so the strip appears once.
                edge, tile_v = 0.28, 3.0
                bands = [(0, 0), (edge, edge)]
                direction = 1
                while bands[-1][0] < slope:
                    start, v = bands[-1]
                    length = min(slope - start, tile_v - 2 * edge)
                    bands.append((start + length, v + direction * length))
                    direction *= -1
            winding = (0, 1, 2, 3) if y > 0 else (3, 2, 1, 0)
            for (s0, v0), (s1, v1) in zip(bands, bands[1:]):
                y0, y1 = y * s0 / slope, y * s1 / slope
                z0, z1 = ridge + (z - ridge) * s0 / slope, ridge + (z - ridge) * s1 / slope
                points = [(-end, y0, z0), (end, y0, z0), (end, y1, z1), (-end, y1, z1)]
                coords = [(-end, v0), (end, v0), (end, v1), (-end, v1)]
                mesh(stage, "Roof slope", roof, points, [winding], [[coords[i] for i in winding]])
            box(stage, "Eave or cut flashing", trim, 0, y, z - 0.075, 2 * end, 0.09, 0.105)
        for x in (-hx, hx):
            y = -depth * 0.095 if x < 0 else cut_y
            z = ridge - rise * abs(y) / eave
            points = [(x, y, height), (x, hy, height), (x, hy, height + rise * (1 - hy / eave)),
                      (x, 0, ridge), (x, y, z)]
            mesh(stage, "Gable", upper, points, [(0, 1, 2, 3, 4)])
    else:
        start, end = depth * 0.10, hy + overhang
        box(stage, "Flat roof sample", roof, 0, (start + end) / 2, height, width + 0.56, end - start, 0.19)
        box(stage, "Cut roof flashing", trim, 0, start, height - 0.035, width + 0.60, 0.085, 0.24)
        box(stage, "Rear coping", trim, 0, hy, height + 0.19, width + 0.60, 0.31, 0.09)

    for y in (-0.25 * depth, 0.14 * depth):
        across = max(2, round(width / 6))
        for i in range(across):
            table(stage, width * ((i + 0.5) / across - 0.5), y)


def block(stage, name, material, x, y, w, d, height, front_floor, step, tall=1.5):
    box(stage, name, material, x, y, 0, w, d, height)
    frame = mat("Context window shadow metal", (0.27, 0.30, 0.31))
    window = tile("Review_WindowBand", "T_Land_WindowBand")
    z = front_floor
    while z + tall < height - 0.35:
        pane(stage, f"{name} window band", window, x, y-d/2-0.017, z, z+tall, w-0.85, band=True)
        pane(stage, f"{name} return window band", window, x+w/2+0.017, y, z, z+tall, d-0.85, along_y=True, band=True)
        box(stage, "Band sill", frame, x, y - d/2 - 0.025, z - 0.066, w - 0.68, 0.13, 0.067)
        z += step
    box(stage, "Block coping", frame, x, y, height, w + 0.10, d + 0.10, 0.095)


def street(stage, theme, originals, hall_theme=None):
    paving = tile("Land_Paving")
    grass = art005_surface("Grass")
    asphalt = art005_surface("Asphalt")
    roadside = paving if theme in {"Millbrook", "Central"} else grass
    patch(stage, "Site ground", roadside, 0, 0, 180, 160, -0.012)
    patch(stage, "Westbound street", asphalt, 0, -15.25, 100, 6.35, 0.002)
    patch(stage, "Walkway", paving, 0, -11.65, 75, 0.98, 0.016)
    marking = mat("Painted street marking", (0.87, 0.85, 0.77))
    for x in range(-36, 44, 6):
        patch(stage, "Road dash", marking, x, -15.2, 2.4, 0.10, 0.019)
    car_paints = [(0.23, 0.32, 0.41), (0.49, 0.56, 0.57), (0.48, 0.18, 0.13)]
    for i, x in enumerate((-11.0, 7.0, 18.0)):
        colour = mat(f"Context exterior paint {i}", car_paints[i], 0.32, 0.3)
        place(stage, originals, "Car_Saloon" if i % 2 else "Car_Hatchback", x, -13.1 if i != 1 else -17.2,
              0.016, 90 if i != 1 else -90, swaps={"CarPaint": colour})
    place(stage, originals, "BikeRack", 7.3, -8.67, 0.029, 0)
    place(stage, originals, "Bench_Outdoor", -7.3, -8.67, 0.029, 0)
    for x in (-16.4, 16.4):
        place(stage, originals, "LampPost", x, -11.4, 0.02)

    def tree(x, y, scale=0.7, z=0.015, alt=False):
        place(stage, originals, "Tree_Deciduous_B" if alt else "Tree_Deciduous_A", x, y, z, x * 17, scale)

    if theme == "WillowGreen":
        patch(stage, "Stubble field", tile("Land_Field"), -4.5, 19.3, 40, 20, 0.010)
        patch(stage, "Pasture", tile("Land_FieldGreen"), -24, 3, 18, 18, 0.011)
        patch(stage, "Gravel farmyard", tile("Land_Gravel"), 19.5, 11.0, 15, 28, 0.016)
        patch(stage, "Gravel lay-by", tile("Land_Gravel"), -15.2, -6.5, 6, 9.4, 0.018)
        for x in range(-24, 15, 3):
            place(stage, originals, "Fence_Wood_3m", x, 9.66, 0.023)
        place(stage, originals, "Farmhouse", 17.5, 3.9, 0.021, 0, swaps={"Land_BrickRed": tile("Land_Render")})
        place(stage, originals, "Barn", 23.3, 17.3, 0.021, 0)
        for a in range(5):
            tree(-20 + a * 3.0, 4.7 + a * 0.67, 0.52, alt=a % 2)
        tree(-14, -4.4, 0.91, alt=True)
    elif theme == "Millbrook":
        patch(stage, "High street", asphalt, -17.9, 5.0, 6.8, 33, 0.005)
        patch(stage, "High street footway", paving, -13.55, 5.0, 1.55, 33, 0.017)
        materials = ("Land_BrickBrown", "Land_Render", "Land_BrickYellow", "Land_BrickRed")
        for i, name in enumerate(("Shop_Terrace", "Shop_Terrace_B", "House_Terrace", "House_Terrace_B")):
            place(stage, originals, name, -25.8, -8.0 + 5.63 * i, 0.02, 90,
                  swaps={"Land_BrickRed": tile(materials[i])})
        place(stage, originals, "Shop_Terrace_B", 13.9, 13.0, 0.02, 0,
              swaps={"Land_BrickRed": tile("Land_BrickYellow")})
        place(stage, originals, "Shop_Terrace", 19.7, 13.0, 0.02, 0)
        tree(17.6, -6, 0.72, alt=True)
    elif theme == "Kingsmead":
        patch(stage, "Leisure centre parking", asphalt, 18.3, -5.0, 10.4, 13.4, 0.010)
        for i in range(5):
            patch(stage, "Parking bay stripe", marking, 17.9, -10.5 + i * 2.8, 5.0, 0.085, 0.019)
        for i, material in enumerate(("Land_Render", "Land_BrickYellow", "Land_BrickBrown")):
            x, y = (-21.0 + i * 13, 17.5)
            place(stage, originals, "House_Detached", x, y, 0.017, 8 - 7 * i,
                  swaps={"Land_BrickRed": tile(material), "Land_RoofTile": tile("Land_RoofSlate") if i == 1 else tile("Land_RoofTile")})
            patch(stage, "Drive", paving, x + 3.45, y - 5.6, 3.0, 3.5, 0.018)
            for k in range(3):
                place(stage, originals, "Hedge_2m", x - 5.0 + k * 2.0, y - 5.7, 0.017, 0, 0.9)
        for x, y in [(-14, 1.3), (14.5, 2.6), (-23, 10.0), (18.9, 13)]:
            tree(x, y, 0.8, alt=x > 0)
    elif theme == "Ashford":
        patch(stage, "Campus lawn", tile("Land_FieldGreen"), 0, 14.0, 34, 13, 0.010)
        patch(stage, "Quad walk", paving, 0, 9.8, 41, 2.4, 0.024)
        patch(stage, "Campus approach", paving, -13.6, 2.7, 3.1, 22, 0.025)
        concrete = tile("Land_Concrete")
        block(stage, "Teaching block", concrete, -11.4, 17.1, 22, 11.0, 12.1, 1.5, 3.65, 1.75)
        block(stage, "Library", tile("Land_BrickYellow"), 17.6, 13.4, 12.55, 9.0, 9.3, 1.6, 3.3, 1.62)
        for x, y in [(-15.9, -5.0), (-15.9, 3.7), (12.2, 8.0), (17.8, 6.6)]:
            tree(x, y, 0.71, alt=x < 0)
    else:
        tower_glass = tile("Land_TowerGlass")
        concrete = tile("Land_Concrete")
        for i, (x, y, w, d, ht) in enumerate([(-17.7, 18.1, 9.0, 9.2, 21.6), (-7.0, 23.6, 9.0, 9.6, 25.2)]):
            box(stage, "Tower podium", concrete, x, y, 0, w + 0.38, d + 0.35, 2.0)
            box(stage, "Curtain tower", tower_glass, x, y, 1.84, w, d, ht - 1.84)
            for z in range(1, round(ht / 3.6)):
                if z % 2 == i:
                    box(stage, "Tower slab edge", concrete, x, y, z * 3.6, w + 0.12, d + 0.12, 0.16)
            box(stage, "Tower cap", concrete, x, y, ht, w + 0.18, d + 0.18, 0.16)
        block(stage, "Brick warehouse", tile("Land_BrickBrown"), 16.7, 13.4, 15.5, 10.0, 10.4, 1.8, 4.0, 2.1)
        soil = mat("Planter soil", (0.22, 0.17, 0.11))
        for x, y in [(14.7, -8.2), (17.5, -4.3), (18.3, 0.5), (-15.5, -6.3)]:
            place(stage, originals, "Planter_Tree", x, y, 0.021)
            box(stage, "Planting soil", soil, x, y, 0.286, 1.568, 1.568, 0.172)
            tree(x, y, 0.58, 0.455, alt=True)
    if hall_theme:
        # ART-006's scenery uses a 22 × 14 m blockout. Move nearby objects
        # outward for the wider hall while keeping the existing context meshes.
        if HALLS[hall_theme].size[0] > 22:
            for obj in stage.objects:
                if obj.type != "EMPTY":
                    continue
                if abs(obj.location.x) >= 12:
                    obj.location.x += math.copysign(4.5, obj.location.x)
                if obj.location.y >= 8:
                    obj.location.y += 2.5
                if -9.0 < obj.location.y < -8.5:
                    obj.location.y -= 2.0
        art008_hall(stage, hall_theme)
    else:
        hall(stage, theme, originals)


def load_street_context(originals):
    with bpy.data.libraries.load(str(BASE.parent / "Environment/Environment.blend"), link=False) as (source, target):
        target.collections = [name for name in CONTEXT if name in source.collections]
    for collection in target.collections:
        originals[collection.name] = collection.objects[collection.name]
    assert set(CONTEXT) <= originals.keys(), "Missing ART-005 context models"


def street_reviews(originals, themes):
    load_street_context(originals)
    for theme in themes:
        stage = new_stage(theme, True)
        street(stage, theme, originals)
        target, scale = {
            "WillowGreen": ((4.4, 3.7, 3.65), 62),
            "Millbrook": ((-3.3, 0.45, 3.85), 63),
            "Kingsmead": ((0.2, 2.1, 3.9), 58),
            "Ashford": ((-0.4, 1.7, 4.4), 58),
            "Central": ((-0.5, 4.7, 8.6), 64),
        }[theme]
        camera(stage, target, (11.8, -14.1, 18.2), scale)
        capture(stage, REVIEW / f"street_{theme}.png")
        clear_stage(stage)


def art008_reviews(originals, themes):
    load_street_context(originals)
    offset = (13, -13, 18.4)
    for theme in themes:
        reference = LOCAL_PAIRS[theme]
        stage = new_stage(f"{theme} street", True)
        street(stage, reference, originals, hall_theme=theme)
        w, d, h = HALLS[theme].size
        camera(stage, (0.4, 1.8, h * 0.54), offset, max(39, 1.38 * (w + d) / math.sqrt(2)))
        capture(stage, REVIEW / f"street_{theme}.png")
        clear_stage(stage)

        stage = new_stage(f"{theme} and {reference}", True)
        stage.render.resolution_x, stage.render.resolution_y = 1500, 760
        backdrop = mat("Comparison backdrop", (0.50, 0.52, 0.52))
        patch(stage, "Comparison ground", backdrop, 0, 0, 150, 150, 0)
        ref_w, ref_d, ref_h = HALLS[reference].size
        projections = [(w + d) / math.sqrt(2), (ref_w + ref_d) / math.sqrt(2)]
        span = sum(projections) + 13
        for sign, name, other in [(-1, theme, 1), (1, reference, 0)]:
            old_objects = set(stage.objects)
            art008_hall(stage, name)
            shift = sign * (projections[other] / 2 + 2.0) / math.sqrt(2)
            for obj in set(stage.objects) - old_objects:
                obj.location.x += shift
                obj.location.y += shift
        camera(stage, (0, 0, max(h, ref_h) * 0.53), offset, span)
        capture(stage, REVIEW / f"compare_{theme}_{reference}.png")
        clear_stage(stage)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("mode", choices=("all", "models", "streets", "art008"))
    parser.add_argument("--names", nargs="+", help="Render selected model or theme names in this mode.")
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:])
    originals = {name: bpy.data.objects[name] for name in SPEC}
    if args.names and args.mode == "all":
        parser.error("--names requires models, streets or art008 mode")
    if args.mode in ("models", "all"):
        model_reviews(originals, args.names or SPEC)
    if args.mode in ("streets", "all"):
        street_reviews(originals, args.names or THEMES)
    if args.mode == "art008":
        art008_reviews(originals, args.names or LOCAL_PAIRS)
