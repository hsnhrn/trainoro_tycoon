"""Bake ART-022 and rebuild its review sheets.
Run with host Python (NumPy, Pillow and SciPy):
    python3 ArtSource/Characters/scripts/art022_patterns.py
Each Blender worker loads one source body and exits before the next worker starts.
"""

import argparse
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile

import numpy as np


ROOT = Path(__file__).resolve().parents[1]
EXPORT = ROOT / "export"
REVIEW = ROOT / "review/ART-022"
BLENDER = Path("/media/hsn548/F2BAA4BCBAA47F2B/AI_Tools/Blender/blender-5.2.3-linux-x64/blender")
QA = Path("/home/hsn548/.claude/plugins/cache/blender-agent-skills/blender-agent-skills/1.1.0/skills/blender-asset-qa/scripts")
BODIES = ("Member_A_v2", "Member_B", "Member_C", "Member_D", "Member_E")
FULL_REVIEW = BODIES[:2]
CUTS = ("Sport1", "Sport2", "Sport3")
UV_SIZE = 1024
QUADRANT = 512
SAMPLES = 5
PADDING = 4
PATTERNS = ("Stripes", "Hoops", "Sash", "Halves", "Chevron", "Side panels", "Yoke", "Pinstripes")
PATTERN_FILES = ("_Patterns.png", "_Patterns2.png")
TILE_WIDTH, TILE_HEIGHT = 280, 506
METRES_PER_ROW = 1.96


def outfit_file(body, suffix):
    return EXPORT / body / (body + suffix)


def json_write(path, data):
    path.write_text(json.dumps(data, indent=2) + "\n")


def extract(body, work):
    import bpy
    from render_sportswear import reset

    sys.path.insert(0, str(QA))
    import qa_check

    rig = bpy.data.objects[body]
    reset(rig)
    rig.data.pose_position = "REST"
    bpy.context.view_layer.update()
    arrays = {}
    for cut in CUTS:
        obj = bpy.data.objects[f"{body}_Outfit_{cut}"]
        mesh = obj.data
        mesh.calc_loop_triangles()
        uv = mesh.uv_layers.active
        # The source rig is upright, front -Y and anatomical right -X.
        # Remove the rig's translation without removing its real-world scale.
        verts = np.array([obj.matrix_world @ v.co - rig.matrix_world.translation for v in mesh.vertices])
        arrays[f"{cut}_xyz"] = verts[[tuple(t.vertices) for t in mesh.loop_triangles]]
        arrays[f"{cut}_uv"] = np.array([[uv.uv[i].vector[:] for i in t.loops] for t in mesh.loop_triangles])
    for key in ("upperarm_l", "upperarm_r"):
        bone = rig.data.bones[key]
        arrays[key] = np.array(rig.matrix_world.to_3x3() @ bone.head_local)
    np.savez(work / "geometry.npz", **arrays)

    qa = {}
    for cut in CUTS:
        outfit = bpy.data.objects[f"{body}_Outfit_{cut}"]
        outfit.hide_set(False)
        qa[cut] = qa_check.run(
            objects=[f"{body}_Body", outfit.name], profile="game", no_modifiers=True
        )
        outfit.hide_set(True)
    json_write(work / "source_QA.json", qa)


def pattern_bits(points, shoulder_z, panel_y, panel_x):
    x, y, z = points.T
    z = z - shoulder_z

    def bands(coordinate, pitch, width):
        return np.abs((coordinate + pitch / 2) % pitch - pitch / 2) < width / 2

    # Widths are perpendicular to the lines in the frontal plane.
    sash_slope = 1.22
    chevron_slope = 0.58
    shapes = (
        bands(x, 0.12, 0.06),
        bands(z + 0.045, 0.14, 0.07),
        np.abs(z + 0.22 + x * sash_slope) < 0.06 * np.hypot(1, sash_slope),
        x < 0,
        np.abs(z + 0.205 - np.abs(x) * chevron_slope) < 0.04 * np.hypot(1, chevron_slope),
        (np.abs(y - panel_y) < 0.04) & (np.abs(x) > panel_x) & (z < -0.115),
        z > -0.10,
        bands(x, 0.04, 0.009),
    )
    bits = np.zeros(len(x), np.uint8)
    for channel, shape in enumerate(shapes):
        bits |= shape.astype(np.uint8) << channel
    return bits


def panel_reference(shirt_xyz, shoulder_z):
    # Find the side-seam depth on both sides of the classic shirt at waist height.
    vertices = shirt_xyz.reshape(-1, 3)
    waist = vertices[np.abs(vertices[:, 2] - (shoulder_z - 0.32)) < 0.035]
    side_x = np.abs(waist[:, 0])
    flank = waist[side_x >= np.quantile(side_x, 0.90)]
    return float(np.median(flank[:, 1])), float(np.median(np.abs(flank[:, 0])) - 0.065)


def shirt_triangles(uv_pixels):
    # CHAR-005 places tops in the upper 328 px of the 512 px outfit quadrant,
    # from local y=4 through y=332. Shorts start at y=348.
    return uv_pixels[:, :, 1].mean(axis=1) < 340


def raster(uv, xyz, shirt, reference):
    size = QUADRANT * SAMPLES
    # Subpixel ownership follows the source atlas's triangle order at any
    # overlapping UVs. Encode all eight channels in one byte per sample.
    region = np.zeros((size, size), np.uint8)
    bits = np.zeros_like(region)
    overlap = np.zeros((size, size), bool)
    for triangle, points, is_shirt in zip(uv * SAMPLES, xyz, shirt):
        lo = np.floor(triangle.min(axis=0)).astype(int).clip(0, size - 1)
        hi = np.floor(triangle.max(axis=0)).astype(int).clip(0, size - 1) + 1
        a, b, c = triangle
        u, v = b - a, c - a
        det = u[0] * v[1] - u[1] * v[0]
        if abs(det) < 1e-10:
            continue
        x = np.arange(lo[0], hi[0])[None, :] + 0.5 - a[0]
        y = np.arange(lo[1], hi[1])[:, None] + 0.5 - a[1]
        w1 = (x * v[1] - y * v[0]) / det
        w2 = (u[0] * y - u[1] * x) / det
        w0 = 1 - w1 - w2
        inside = (w0 >= -1e-9) & (w1 >= -1e-9) & (w2 >= -1e-9)
        box = np.s_[lo[1]:hi[1], lo[0]:hi[0]]
        overlap[box] |= inside & (region[box] != 0)
        region[box][inside] = 1 if is_shirt else 2
        if is_shirt:
            world = w0[inside, None] * points[0] + w1[inside, None] * points[1] + w2[inside, None] * points[2]
            bits[box][inside] = pattern_bits(world, *reference)

    block = (QUADRANT, SAMPLES, QUADRANT, SAMPLES)
    shirt_samples = region == 1
    counts = shirt_samples.reshape(block).sum(axis=(1, 3))
    values = np.empty((QUADRANT, QUADRANT, len(PATTERNS)), np.uint8)
    for idx in range(len(PATTERNS)):
        covered = ((bits & (1 << idx) != 0) & shirt_samples).reshape(block).sum(axis=(1, 3))
        # Normalize by valid shirt samples at an island contour. The mesh
        # clips the silhouette and this avoids attenuation into its padding.
        values[:, :, idx] = np.rint(covered * 255 / np.maximum(counts, 1))
    centres = region[SAMPLES // 2::SAMPLES, SAMPLES // 2::SAMPLES]
    shirt_overlap = (overlap & shirt_samples).reshape(block).sum(axis=(1, 3))
    return values, centres, shirt_overlap


def bake(body, work):
    from PIL import Image, PngImagePlugin
    from scipy.ndimage import distance_transform_edt

    source = np.asarray(Image.open(outfit_file(body, "_OutfitsMask.png")))
    assert source.shape[:2] == (UV_SIZE, UV_SIZE)
    mask = np.zeros((UV_SIZE, UV_SIZE, len(PATTERNS)), np.uint8)
    permission = np.zeros((UV_SIZE, UV_SIZE), bool)
    total = np.zeros(len(PATTERNS), np.int64)
    total_main_shirt = 0
    total_shirt = 0
    designs = {}
    with np.load(work / "geometry.npz") as geo:
        assert geo["upperarm_r"][0] < 0 < geo["upperarm_l"][0]
        shoulder_z = float((geo["upperarm_l"][2] + geo["upperarm_r"][2]) / 2)
        for k, cut in enumerate(CUTS, start=1):
            ox, oy = (k % 2) * QUADRANT, (1 - k // 2) * QUADRANT
            box = np.s_[oy:oy + QUADRANT, ox:ox + QUADRANT]
            uv = geo[f"{cut}_uv"] * [UV_SIZE, -UV_SIZE] + [-ox, UV_SIZE - oy]
            xyz = geo[f"{cut}_xyz"]
            shirt = shirt_triangles(uv)
            assert shirt.any() and (~shirt).any(), (body, cut)
            assert (uv[:, :, 1][shirt] < 340).all(), (body, cut, "unexpected UV layout")
            if k == 1:
                panel_y, panel_x = panel_reference(xyz[shirt], shoulder_z)
            values, centres, overlap = raster(uv, xyz, shirt, (shoulder_z, panel_y, panel_x))
            green = source[box][:, :, 1]
            main = (source[box][:, :, 0] > 127) & (green == 0)
            interior = centres == 1
            distance, nearest = distance_transform_edt(~interior, return_indices=True)

            # Include trim texels as zero-valued nearest sources. Grow only
            # into unused texels that the existing outfit mask permits.
            values[~(main & interior)] = 0
            padding = (centres == 0) & (distance <= PADDING) & main
            values[padding] = values[nearest[0][padding], nearest[1][padding]]
            permission[box] = (interior & main) | padding
            mask[box] = values

            live = main & interior
            shirt_texels = int(interior.sum())
            main_shirt_texels = int(live.sum())
            sums = values[live].sum(axis=0, dtype=np.int64)
            total += sums
            total_shirt += shirt_texels
            total_main_shirt += main_shirt_texels
            edge_values = (values[live] > 0) & (values[live] < 255)
            assert (sums > 0).all() and (sums < main_shirt_texels * 255).all(), (body, cut, sums)
            assert edge_values.any(axis=0).all(), (body, cut, "missing anti-aliasing")
            designs[cut] = {
                "shirt_uv_texels": shirt_texels,
                "main_shirt_uv_texels": main_shirt_texels,
                "coverage_pct": coverage(sums, shirt_texels),
                "coverage_pct_main_only": coverage(sums, main_shirt_texels),
                "antialiased_texels": dict(zip(PATTERNS, edge_values.sum(axis=0).tolist())),
                "nonzero_padding_texels": int(np.count_nonzero(values[padding].any(axis=1))),
                "shader_main_texels_on_shorts": int(np.count_nonzero(main & (centres == 2))),
                "overlapping_shirt_subsamples": int(overlap.sum()),
                "overlapping_shirt_subsamples_in_main_area": int(overlap[live].sum()),
            }

    png_info = PngImagePlugin.PngInfo()
    png_info.add(b"gAMA", (100000).to_bytes(4, "big"))
    file_bytes = {}
    for idx, suffix in enumerate(PATTERN_FILES):
        target = EXPORT / (body + suffix)
        start = idx * 4
        expected = mask[:, :, start:start + 4]
        Image.fromarray(expected).save(target, pnginfo=png_info, optimize=True)
        with Image.open(target) as saved:
            assert saved.mode == "RGBA" and saved.size == (UV_SIZE, UV_SIZE)
            assert saved.info.get("gamma") == 1.0 and "srgb" not in saved.info
            assert np.array_equal(expected, np.asarray(saved))
            assert not np.asarray(saved)[~permission].any()
        file_bytes[target.name] = target.stat().st_size

    # Assert data coverage against the published atlas independently of PNG alpha semantics.
    painted = mask.any(axis=2)
    assert not painted[(source[:, :, 0] <= 127) | (source[:, :, 1] > 0)].any()
    assert not painted[QUADRANT:, :QUADRANT].any()
    print(f"{body}: {total_shirt} shirt texels; {coverage(total, total_shirt)}", flush=True)
    return {
        "coverage_pct": coverage(total, total_shirt),
        "coverage_pct_main_only": coverage(total, total_main_shirt),
        "designs": designs,
        "anatomy_m": {"shoulder_z": shoulder_z, "side_panel_y": panel_y},
        "file_bytes": file_bytes,
        "source_mesh_qa": json.loads((work / "source_QA.json").read_text()),
        "nonzero_texels_outside_allowed_area": int(np.count_nonzero(painted & ~permission)),
    }


def coverage(sums, area):
    return dict(zip(PATTERNS, np.round(100 * sums / (255 * area), 3).tolist()))


def review_channels(body):
    return tuple(range(len(PATTERNS))) if body in FULL_REVIEW else (0, 2)


def prepare_preview(body, work):
    import colorsys
    from PIL import Image

    base = np.array(Image.open(outfit_file(body, "_Outfits.png")).convert("RGBA"))
    source = np.asarray(Image.open(outfit_file(body, "_OutfitsMask.png")), dtype=np.float32) / 255
    channels = [np.asarray(Image.open(EXPORT / (body + suffix))) for suffix in PATTERN_FILES]
    rgb = base[:, :, :3].astype(np.float32) / 255

    def tint_fabric(fabric, color):
        hue, saturation, value = colorsys.rgb_to_hsv(*(c / 255 for c in color))
        fabric_value = fabric.max(axis=2)
        fabric_sat = (fabric_value - fabric.min(axis=2)) / np.maximum(fabric_value, 1e-8)
        shade = np.minimum(fabric_value * (0.55 + value * 0.6), 1)
        sat = (fabric_sat * 0.15 + saturation * 0.85)[:, :, None]
        return shade[:, :, None] * (1 - sat + sat * colorsys.hsv_to_rgb(hue, 1, 1))

    main, trim = source[:, :, 0, None], source[:, :, 1, None]
    navy = tint_fabric(rgb, (25, 48, 90))
    white = tint_fabric(rgb, (248, 249, 253))
    for channel in review_channels(body):
        pattern = channels[channel // 4][:, :, channel % 4, None].astype(np.float32) / 255
        tinted = rgb * (1 - main) + main * (navy * (1 - pattern) + white * pattern)
        tinted = tinted * (1 - trim) + trim * tint_fabric(tinted, (248, 249, 253))
        base[:, :, :3] = np.rint(tinted * 255).clip(0, 255).astype(np.uint8)
        Image.fromarray(base).save(work / f"tint_{channel}.png")


def render(body, work):
    import math
    import bpy
    from mathutils import Matrix, Vector
    from char005_review import unshadowed_preview
    from render_sportswear import reset

    scene = bpy.context.scene
    rig = bpy.data.objects[body]
    reset(rig)
    rig.data.pose_position = "POSE"
    for side, sign in (("l", 1), ("r", -1)):
        arm = rig.pose.bones[f"upperarm_{side}"]
        direction = rig.pose.bones[f"lowerarm_{side}"].head - arm.head
        tilt = math.atan2(-direction.z, abs(direction.x))
        pivot = Matrix.Translation(arm.head)
        rotation = Matrix.Rotation(sign * (math.radians(65) - tilt), 4, "Y")
        arm.matrix = pivot @ rotation @ pivot.inverted() @ arm.matrix
        bpy.context.view_layer.update()

    # Build one orthographic render per cut with front and rear rows. Freeze
    # the posed geometry per source mesh, then instance it across the sheet.
    for obj in scene.objects:
        obj.hide_render = True
    origin = rig.matrix_world.translation.copy()
    skin = unshadowed_preview("Skin review", outfit_file(body, "_Atlas.png"))
    materials = {
        index: unshadowed_preview(PATTERNS[index], work / f"tint_{index}.png")
        for index in review_channels(body)
    }

    def posed_mesh(obj):
        obj.hide_set(False)
        bpy.context.view_layer.update()
        evaluation = obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
        mesh = bpy.data.meshes.new_from_object(evaluation)
        mesh.transform(Matrix.Translation(-origin) @ evaluation.matrix_world)
        mesh.materials.clear()
        mesh.materials.append(skin)
        return mesh

    camera_data = bpy.data.cameras.new("Kit review camera")
    camera = bpy.data.objects.new(camera_data.name, camera_data)
    scene.collection.objects.link(camera)
    scene.camera = camera
    camera_data.type = "ORTHO"
    camera.location = (0, -6, METRES_PER_ROW)
    camera.rotation_euler = Vector((0, 1, 0)).to_track_quat("-Z", "Y").to_euler()
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 12
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 2
    scene.cycles.transparent_max_bounces = 8
    scene.render.threads_mode = "FIXED"
    scene.render.threads = 2
    scene.render.film_transparent = True
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "None"
    scene.view_settings.exposure = 0
    scene.view_settings.gamma = 1

    skin_mesh = posed_mesh(bpy.data.objects[f"{body}_Body"])
    channels = review_channels(body)
    width = METRES_PER_ROW * TILE_WIDTH / TILE_HEIGHT
    for cut in CUTS if body in FULL_REVIEW else CUTS[:1]:
        gear_mesh = posed_mesh(bpy.data.objects[f"{body}_Outfit_{cut}"])
        figures = []
        for col, channel in enumerate(channels):
            for row, angle in enumerate((math.pi, 0)):
                for mesh, material in ((skin_mesh, skin), (gear_mesh, materials[channel])):
                    figure = bpy.data.objects.new("Kit figure", mesh)
                    scene.collection.objects.link(figure)
                    figure.location = ((col - (len(channels) - 1) / 2) * width, 0, row * METRES_PER_ROW + 0.07)
                    figure.rotation_euler.z = angle
                    figure.material_slots[0].link = "OBJECT"
                    figure.material_slots[0].material = material
                    figures.append(figure)
        scene.render.resolution_x = TILE_WIDTH * len(channels)
        scene.render.resolution_y = TILE_HEIGHT * 2
        camera_data.ortho_scale = max(width * len(channels), 2 * METRES_PER_ROW)
        scene.render.filepath = str(work / f"{cut}.png")
        bpy.ops.render.render(write_still=True)
        for obj in figures:
            bpy.data.objects.remove(obj, do_unlink=True)
        bpy.data.meshes.remove(gear_mesh)


BG = (22, 30, 43)
CELL = (30, 42, 58)
INK = (235, 242, 249)
MUTED = (167, 187, 207)


def label(draw, point, title, size=21, fill=INK, anchor=None):
    from PIL import ImageFont

    draw.text(point, title, font=ImageFont.load_default(size=size), fill=fill, anchor=anchor)


def pattern_sheet(body, cut, work):
    from PIL import Image, ImageDraw

    frames = Image.open(work / f"{cut}.png").convert("RGBA")
    gutter, header, label_height = 78, 62, 33
    page = Image.new("RGB", (gutter + frames.width, header + 2 * (TILE_HEIGHT + label_height)), BG)
    draw = ImageDraw.Draw(page)
    label(draw, (22, 15), f"{body}  /  {cut}", 28)
    label(draw, (gutter + frames.width - 22, 20), "NAVY / WHITE", 18, MUTED, "ra")
    for row, view in enumerate(("FRONT", "BACK")):
        y = header + row * (TILE_HEIGHT + label_height)
        label(draw, (gutter // 2, y + TILE_HEIGHT // 2), view, 16, MUTED, "mm")
        for col, pattern in enumerate(PATTERNS):
            x = gutter + col * TILE_WIDTH
            draw.rectangle((x, y, x + TILE_WIDTH - 3, y + TILE_HEIGHT - 1), fill=CELL)
            piece = frames.crop((col * TILE_WIDTH, row * TILE_HEIGHT, (col + 1) * TILE_WIDTH, (row + 1) * TILE_HEIGHT))
            page.paste(piece, (x, y), piece)
            label(draw, (x + TILE_WIDTH // 2, y + TILE_HEIGHT + label_height // 2), pattern, 19, anchor="mm")
    page.save(REVIEW / f"{body}_{cut}.png")


def contact_sheet(workspaces):
    from PIL import Image, ImageDraw

    tile_width, tile_height = 210, 380
    side, header = 155, 94
    page = Image.new("RGB", (side + 4 * tile_width, header + len(BODIES) * tile_height), BG)
    draw = ImageDraw.Draw(page)
    label(draw, (22, 14), "Sport1  /  Stripes & sash", 28)
    columns = (("Stripes", "Front"), ("Stripes", "Back"), ("Sash", "Front"), ("Sash", "Back"))
    for col, (pattern, view) in enumerate(columns):
        label(draw, (side + col * tile_width + tile_width // 2, 65), f"{pattern} / {view}", 17, MUTED, "mm")
    for row, body in enumerate(BODIES):
        frames = Image.open(workspaces[body] / "Sport1.png").convert("RGBA")
        top = header + row * tile_height
        label(draw, (22, top + tile_height // 2), body, 19, anchor="lm")
        for col, (pattern, view) in enumerate(columns):
            frame_col = review_channels(body).index(PATTERNS.index(pattern))
            frame_row = int(view == "Back")
            piece = frames.crop((frame_col * TILE_WIDTH, frame_row * TILE_HEIGHT,
                                 (frame_col + 1) * TILE_WIDTH, (frame_row + 1) * TILE_HEIGHT))
            piece = piece.resize((tile_width, tile_height), Image.Resampling.LANCZOS)
            x = side + col * tile_width
            draw.rectangle((x, top, x + tile_width - 3, top + tile_height - 3), fill=CELL)
            page.paste(piece, (x, top), piece)
    page.save(REVIEW / "Contact_Stripes_Sash.png")


def uv_overlay():
    from PIL import Image, ImageDraw

    side, header, tile, stride = 148, 106, 250, 258
    page = Image.new("RGB", (side + stride * len(PATTERNS), header + stride * len(BODIES)), BG)
    draw = ImageDraw.Draw(page)
    label(draw, (22, 14), "Kit pattern masks in outfit UV space", 29)
    label(draw, (22, 50), "Cyan  /  second colour coverage     ·     Atlas order  /  Sport2, Sport3, Street, Sport1", 19, MUTED)
    for col, pattern in enumerate(PATTERNS):
        label(draw, (side + col * stride + tile // 2, header - 16), pattern, 17, INK, "mm")
    for row, body in enumerate(BODIES):
        y = header + row * stride
        label(draw, (22, y + tile // 2), body, 18, anchor="lm")
        atlas = np.asarray(Image.open(outfit_file(body, "_Outfits.png")).convert("RGB"), dtype=np.float32)
        atlas = atlas * 0.46 + np.array([14, 18, 24])
        for file_index, suffix in enumerate(PATTERN_FILES):
            patterns = np.asarray(Image.open(EXPORT / (body + suffix)))
            for channel in range(4):
                p = (patterns[:, :, channel, None] / 255) * 0.88
                rgb = atlas * (1 - p) + np.array([70, 234, 239]) * p
                overlay = Image.fromarray(np.rint(rgb).astype(np.uint8)).resize((tile, tile), Image.Resampling.LANCZOS)
                x = side + (file_index * 4 + channel) * stride
                page.paste(overlay, (x, y))
                draw.rectangle((x, y, x + tile - 1, y + tile - 1), outline=(71, 89, 107))
    page.save(REVIEW / "UV_Overlay.png")


def blender_job(body, stage, work):
    import time

    env = dict(os.environ, PYTHONDONTWRITEBYTECODE="1")
    cmd = [
        str(BLENDER), "-b", str(ROOT / f"{body}.blend"), "-noaudio", "-t", "2",
        "--python-exit-code", "1", "-P", str(Path(__file__).resolve()),
        "--", "--worker", stage, body, str(work),
    ]
    log_path = work / f"{stage}.log"
    start = time.monotonic()
    with log_path.open("w") as log, subprocess.Popen(cmd, stdout=log, stderr=subprocess.STDOUT, env=env) as job:
        try:
            code = job.wait(timeout=600)
        except BaseException:
            job.kill()
            job.wait()
            raise
        if code:
            raise RuntimeError(f"{body} {stage} exited {code}\n{log_path.read_text()[-6000:]}")
    print(f"{body} {stage}: Blender PID {job.pid} exited {code}", flush=True)
    return {"body": body, "stage": stage, "pid": job.pid, "exit_code": code,
            "elapsed_seconds": round(time.monotonic() - start, 2)}


def driver():
    import fcntl

    REVIEW.mkdir(parents=True, exist_ok=True)
    # A directory lock prevents concurrent runs without leaving a lock file.
    lock = os.open(REVIEW, os.O_RDONLY)
    try:
        fcntl.flock(lock, fcntl.LOCK_EX)
        with tempfile.TemporaryDirectory(prefix="art022_", dir=ROOT / "work") as folder:
            report = {
                "texture": {"size": [UV_SIZE, UV_SIZE], "encoding": "linear RGBA8",
                            "channels": dict(zip(PATTERN_FILES, [PATTERNS[:4], PATTERNS[4:]]))},
                "notes": [
                    "Coverage is average linear mask weight over all shirt UV texels, excluding dilation. Main-only coverage also excludes existing trims.",
                    "Dilation is up to four texels past the shirt island, clipped to the original outfit mask R > 0.5 and G == 0.",
                    "Pinstripes use 9 mm ink width for atlas readability.",
                ],
                "bodies": {},
                "blender_processes": [],
            }
            workspaces = {}
            for body in BODIES:
                work = Path(folder) / body
                work.mkdir()
                workspaces[body] = work
                report["blender_processes"].append(blender_job(body, "extract", work))
                report["bodies"][body] = bake(body, work)
                prepare_preview(body, work)
                report["blender_processes"].append(blender_job(body, "render", work))
                if body in FULL_REVIEW:
                    for cut in CUTS:
                        pattern_sheet(body, cut, work)
            contact_sheet(workspaces)
            uv_overlay()
            json_write(EXPORT / "patterns_art022.json", report)
    finally:
        os.close(lock)


if __name__ == "__main__":
    if "--worker" in sys.argv:
        sys.path.insert(0, str(Path(__file__).resolve().parent))
        mode, name, workspace = sys.argv[sys.argv.index("--worker") + 1:]
        {"extract": extract, "render": render}[mode](name, Path(workspace))
        # The portable Blender prefs can load add-ons that block during
        # shutdown. Here every output file is closed and no scene is saved.
        sys.stdout.flush()
        sys.stderr.flush()
        os._exit(0)
    else:
        argparse.ArgumentParser(description=__doc__).parse_args()
        driver()
