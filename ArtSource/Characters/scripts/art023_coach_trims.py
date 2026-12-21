"""Rebuild ART-023 with host Python (NumPy, Pillow and SciPy).

    python3 ArtSource/Characters/scripts/art023_coach_trims.py

Blender reads the original Atlas UVs and renders posed contact sheets.
The host rasterizes the metre-space designs at 5×5 samples per texel.
"""

import argparse
import colorsys
import fcntl
import json
import math
import os
from pathlib import Path
import sys
import subprocess
import tempfile
import traceback

import numpy as np

# Blender runs -P without adding the script directory to sys.path.
sys.path.insert(0, str(Path(__file__).resolve().parent))
sys.dont_write_bytecode = True
from art022_patterns import BLENDER, QA, json_write, label


ROOT = Path(__file__).resolve().parents[1]
EXPORT = ROOT / "export"
REVIEW = ROOT / "review/ART-023"
COACHES = ("Coach_A", "Coach_B")
SIZE = 1024
SAMPLES = 5
PADDING = 4
TILE_W, TILE_H = 300, 490
ROW_M = 1.86
PALETTES = (
    ("Red / white", (185, 29, 49), (250, 249, 246)),
    ("Navy / gold", (23, 45, 93), (249, 188, 39)),
    ("Black / lime", (22, 23, 27), (178, 246, 41)),
)


def asset(body, suffix):
    return EXPORT / body / f"{body}_{suffix}.png"


def extract(body, work):
    import bpy
    from render_sportswear import reset

    sys.path.insert(0, str(QA))
    import qa_check

    rig = bpy.data.objects[body]
    obj = bpy.data.objects[f"{body}_Mesh"]
    reset(rig)
    rig.data.pose_position = "REST"
    bpy.context.view_layer.update()
    mesh = obj.data
    mesh.calc_loop_triangles()
    uv = mesh.uv_layers["Atlas"]
    assert mesh.uv_layers.active == uv
    arrays = {
        "verts": np.array([obj.matrix_world @ v.co - rig.matrix_world.translation for v in mesh.vertices]),
        "tris": np.array([t.vertices[:] for t in mesh.loop_triangles]),
        "uv": np.array([[uv.uv[i].vector[:] for i in t.loops] for t in mesh.loop_triangles]),
    }
    for name in ("upperarm_l", "lowerarm_l", "hand_l", "neck_01"):
        arrays[name] = np.array(rig.matrix_world.to_3x3() @ rig.data.bones[name].head_local)
    np.savez(work / "geometry.npz", **arrays)
    result = qa_check.run(objects=[obj.name], profile="game", no_modifiers=True)
    stats = result["objects"][obj.name]
    assert result["pass"] and stats["tris"] <= 10000 and stats["materials"] == 1
    assert stats["verts_over_4_influences"] == 0
    json_write(work / "qa.json", result)


def edges(tris):
    pairs = np.sort(tris[:, [0, 1, 1, 2, 2, 0]].reshape(-1, 2), axis=1)
    return np.unique(pairs, axis=0, return_counts=True)


def boundary(verts, tris):
    pairs, counts = edges(tris)
    return verts[pairs[counts == 1]]


def distance_to_edges(points, segments):
    distance = np.full(len(points), np.inf)
    for start, end in segments:
        axis = end - start
        t = ((points - start) @ axis / (axis @ axis)).clip(0, 1)
        distance = np.minimum(distance, np.linalg.norm(points - start - t[:, None] * axis, axis=1))
    return distance


def jacket_collar(verts, tris, neck):
    """Select the separate lapel and raised collar shell by its rest-space bounds."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components

    pairs, _ = edges(tris)
    graph = coo_matrix((np.ones(len(pairs)), pairs.T), shape=(len(verts), len(verts)))
    _, component = connected_components(graph, directed=False)
    selected = np.zeros(len(tris), bool)
    for component_id in np.unique(component[tris[:, 0]]):
        faces = component[tris[:, 0]] == component_id
        shell = verts[tris[faces]]
        if np.abs(shell[:, :, 0]).max() < 0.14 and shell[:, :, 2].min() > neck - 0.26:
            selected |= faces
    assert selected.any()
    return selected


class Design:
    def __init__(self, body, geometry, top):
        self.body = body
        self.neck = geometry["neck_01"][2]
        self.shoulder, self.elbow, self.wrist = (geometry[k] for k in ("upperarm_l", "lowerarm_l", "hand_l"))
        verts, tris = geometry["verts"], geometry["tris"]
        rim = boundary(verts, tris[top])
        cutoff = 0.43 if body == "Coach_A" else 0.20
        self.cuff_planes = []
        outward = self.wrist - self.elbow if body == "Coach_A" else self.elbow - self.shoulder
        for sign in (-1, 1):
            cuff_edges = rim[(rim[:, :, 0] * sign > cutoff).all(axis=1)]
            assert len(cuff_edges) >= 3
            points = cuff_edges.reshape(-1, 3)
            center = points.mean(axis=0)
            normal = np.linalg.svd(points - center, full_matrices=False)[2][-1]
            if normal @ (outward * [sign, 1, 1]) < 0:
                normal *= -1
            self.cuff_planes.append((sign, center, normal))
        self.neckline = rim[((np.abs(rim[:, :, 0]) < 0.079) & (rim[:, :, 2] > self.neck - 0.066)).all(axis=1)]
        assert len(self.neckline)
        self.collar_faces = np.zeros(len(tris), bool)
        if body == "Coach_A":
            self.collar_faces[top] = jacket_collar(verts, tris[top], self.neck)

    def stripes(self, points):
        # The stripe sits on the exposed outer face of the sleeve. The
        # centreline follows the upper- and lower-arm directions in rest pose.
        folded = points.copy()
        folded[:, 0] = np.abs(folded[:, 0])
        x, y, z = folded.T
        t = ((x - self.elbow[0]) / (self.wrist[0] - self.elbow[0])).clip(0, 1)
        seam_y = np.interp(t, [0, 1], [self.elbow[1] - 0.024, self.wrist[1] - 0.014])
        # Positions on the inner sleeve and torso fail the outer radial test.
        axis_z = np.interp(x, [self.shoulder[0], self.elbow[0], self.wrist[0]],
                           [self.shoulder[2], self.elbow[2], self.wrist[2]])
        # Correct the width for the change in depth along the forearm.
        depth_scale = np.interp(t, [0, 0.15], [1, 1.3])
        return (x > 0.157) & (z > axis_z + 0.018) & (np.abs(y - seam_y) < 0.018 * depth_scale)

    def shirt(self, points, collar_face):
        x, y, z = points.T
        if collar_face:
            return np.ones(len(points), bool)
        # A plane fitted to each sleeve opening keeps the band uniform
        # around the back of the cuff as well as over its turned-in edge.
        cuff = np.zeros(len(x), bool)
        cuff_width = 0.040 if self.body == "Coach_A" else 0.034
        cuff_min_x = 0.38 if self.body == "Coach_A" else 0.162
        for sign, center, outward in self.cuff_planes:
            cuff |= (x * sign > cuff_min_x) & ((points - center) @ outward > -cuff_width)
        if self.body == "Coach_A":
            zipper = (np.abs(x) < 0.017) & (y < -0.084) & (z < self.neck - 0.06)
            return self.stripes(points) | cuff | zipper

        # The flared polo hem can cross a cuff plane in X/Y. Keep the
        # plane-based band above the underarm, where the sleeve opens.
        cuff &= z > self.neck - 0.26
        collar = (np.abs(x) < 0.105) & (distance_to_edges(points, self.neckline) < 0.019)
        # Match the existing pointed collar leaves on the polo's chest.
        side_x = np.abs(x)
        dz = z - self.neck
        a, b, c = (.015, -.015), (.095, .005), (.065, -.10)
        for start, end in ((a, b), (b, c), (c, a)):
            inside = ((end[0] - start[0]) * (dz - start[1])
                      - (end[1] - start[1]) * (side_x - start[0])) <= 0
            if start == a:
                leaves = inside
            else:
                leaves &= inside
        placket = (np.abs(x) < 0.016) & (dz < -0.064) & (dz > -0.194)
        return cuff | collar | ((y < -0.04) & (placket | leaves))

def raster(body, geo):
    uv = geo["uv"]
    # The character builder packs the tops into the upper-right rectangle.
    # Within that rectangle, the designs are evaluated in metres.
    top = ((uv[:, :, 0] > 0.5) & (uv[:, :, 1] > 0.5)).all(axis=1)
    design = Design(body, geo, top)
    uv_px = uv * [SIZE, -SIZE] + [0, SIZE]
    extent = SIZE * SAMPLES
    # Keep both votes at stacked UVs so conflicts can be quantified and
    # excluded. Non-garment samples also veto trim at shared UV coordinates.
    garment = np.zeros((extent, extent), bool)
    other = np.zeros_like(garment)
    trim = np.zeros_like(garment)
    plain = np.zeros_like(garment)
    for idx, (triangle, pts) in enumerate(zip(uv_px * SAMPLES, geo["verts"][geo["tris"]])):
        lo = np.floor(triangle.min(axis=0)).astype(int).clip(0, extent - 1)
        hi = np.floor(triangle.max(axis=0)).astype(int).clip(0, extent - 1) + 1
        a, b, c = triangle
        u, v = b - a, c - a
        det = u[0] * v[1] - u[1] * v[0]
        if abs(det) < 1e-10:
            continue
        sx = np.arange(lo[0], hi[0])[None, :] + 0.5 - a[0]
        sy = np.arange(lo[1], hi[1])[:, None] + 0.5 - a[1]
        w1 = (sx * v[1] - sy * v[0]) / det
        w2 = (u[0] * sy - u[1] * sx) / det
        w0 = 1 - w1 - w2
        inside = (w0 >= -1e-9) & (w1 >= -1e-9) & (w2 >= -1e-9)
        box = np.s_[lo[1]:hi[1], lo[0]:hi[0]]
        if not top[idx]:
            other[box] |= inside
            continue
        garment[box] |= inside
        world = w0[inside, None] * pts[0] + w1[inside, None] * pts[1] + w2[inside, None] * pts[2]
        vote = design.shirt(world, design.collar_faces[idx])
        trim[box][inside] |= vote
        plain[box][inside] |= ~vote

    def count(grid):
        return grid.reshape(SIZE, SAMPLES, SIZE, SAMPLES).sum(axis=(1, 3))

    covered = count(garment)
    exposed = count(other) > 0
    votes = count(trim & ~plain)
    values = np.rint(votes * 255 / np.maximum(covered, 1)).astype(np.uint8)
    values[exposed] = 0
    conflicts = count(trim & plain)
    return values, covered > 0, exposed, conflicts


def bake(body, work):
    from PIL import Image, PngImagePlugin
    from scipy.ndimage import distance_transform_edt

    cloth = np.asarray(Image.open(asset(body, "ClothMask")))
    assert cloth.shape == (SIZE, SIZE) and np.isin(cloth, (0, 255)).all()
    with np.load(work / "geometry.npz") as geo:
        values, occupied, other, conflict = raster(body, geo)

    allowed = cloth > 0
    interior = occupied & allowed & ~other
    mask = np.where(interior, values, 0).astype(np.uint8)
    distance, nearest = distance_transform_edt(~occupied, return_indices=True)
    padding = ~occupied & ~other & allowed & (distance <= PADDING)
    mask[padding] = mask[tuple(nearest[:, padding])]
    metadata = PngImagePlugin.PngInfo()
    metadata.add(b"gAMA", (100000).to_bytes(4, "big"))
    target = work / asset(body, "TrimMask").name
    Image.fromarray(mask).save(target, pnginfo=metadata, optimize=True)

    with Image.open(target) as saved:
        assert saved.size == (SIZE, SIZE) and saved.mode == "L"
        assert saved.info.get("gamma") == 1.0 and "srgb" not in saved.info
        assert np.array_equal(mask, np.asarray(saved))
    assert not mask[~allowed].any()
    assert not mask[other].any()
    assert ((mask > 0) & (mask < 255)).any()
    assert np.count_nonzero(mask == 255) > 0
    qa = json.loads((work / "qa.json").read_text())
    stats = qa["objects"][f"{body}_Mesh"]
    return {
        "coverage_pct_of_cloth_mask": round(mask.sum() * 100 / cloth.sum(), 3),
        "coverage_pct_on_cloth_islands": round(mask[interior].mean() * 100 / 255, 3),
        "cloth_texels": int(allowed.sum()),
        "trim_texels": int(np.count_nonzero(mask)),
        "antialiased_texels": int(np.count_nonzero((mask > 0) & (mask < 255))),
        "dilated_trim_texels": int(np.count_nonzero(mask[padding])),
        "trim_texels_outside_cloth": int(np.count_nonzero(mask[~allowed])),
        "trim_texels_on_non_garment_uvs": int(np.count_nonzero(mask[other])),
        "conflicting_stacked_cloth_subsamples": int(conflict[allowed].sum()),
        "file_bytes": target.stat().st_size,
        "source_mesh": {
            "triangles": stats["tris"],
            "materials": stats["materials"],
            "vertices_over_four_weights": stats["verts_over_4_influences"],
        },
        "source_qa_pass": qa["pass"],
        "source_qa_warnings": qa["warnings"],
    }


def tint_fabric(rgb, colour):
    hue, saturation, value = colorsys.rgb_to_hsv(*(c / 255 for c in colour))
    fabric_value = rgb.max(axis=2)
    fabric_sat = (fabric_value - rgb.min(axis=2)) / np.maximum(fabric_value, 1e-8)
    shade = np.minimum(fabric_value * (0.55 + value * 0.6), 1)
    sat = (fabric_sat * 0.15 + saturation * 0.85)[:, :, None]
    return shade[:, :, None] * (1 - sat + sat * colorsys.hsv_to_rgb(hue, 1, 1))


def review_textures(body, work):
    from PIL import Image

    base = np.array(Image.open(asset(body, "Atlas")).convert("RGBA"))
    cloth = np.asarray(Image.open(asset(body, "ClothMask")), dtype=np.float32)[:, :, None] / 255
    trim = np.asarray(Image.open(work / asset(body, "TrimMask").name), dtype=np.float32)[:, :, None] / 255
    rgba = base.copy()
    rgb = base[:, :, :3].astype(np.float32) / 255
    main = cloth * (1 - trim)
    for idx, (_, main_colour, trim_colour) in enumerate(PALETTES):
        tinted = rgb * (1 - main) + tint_fabric(rgb, main_colour) * main
        tinted = tinted * (1 - trim) + tint_fabric(tinted, trim_colour) * trim
        rgba[:, :, :3] = np.rint(tinted * 255).clip(0, 255).astype(np.uint8)
        Image.fromarray(rgba).save(work / f"tint_{idx}.png")

    ink = trim * 0.86
    overlay = (base[:, :, :3] * 0.72 + [8, 11, 16]) * (1 - ink) + [65, 244, 233] * ink
    Image.fromarray(np.rint(overlay).astype(np.uint8)).save(work / f"{body}_UV_Overlay.png")


def render(body, work):
    import bpy
    from mathutils import Matrix, Vector
    from char005_review import unshadowed_preview
    from render_sportswear import reset

    scene = bpy.context.scene
    rig = bpy.data.objects[body]
    obj = bpy.data.objects[f"{body}_Mesh"]
    reset(rig)
    rig.data.pose_position = "POSE"
    for side, sign in (("l", 1), ("r", -1)):
        arm = rig.pose.bones[f"upperarm_{side}"]
        direction = rig.pose.bones[f"lowerarm_{side}"].head - arm.head
        tilt = math.atan2(-direction.z, abs(direction.x))
        pivot = Matrix.Translation(arm.head)
        adjustment = Matrix.Rotation(sign * (math.radians(63) - tilt), 4, "Y")
        arm.matrix = pivot @ adjustment @ pivot.inverted() @ arm.matrix
        bpy.context.view_layer.update()

    evaluation = obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
    mesh = bpy.data.meshes.new_from_object(evaluation)
    matrix = evaluation.matrix_world.copy()
    matrix.translation -= rig.matrix_world.translation
    mesh.transform(matrix)
    floor = min(v.co.z for v in mesh.vertices)
    for obj in scene.objects:
        obj.hide_render = True

    width = ROW_M * TILE_W / TILE_H
    for col, (name, _, _) in enumerate(PALETTES):
        material = unshadowed_preview(name, work / f"tint_{col}.png")
        for row, angle in enumerate((math.pi / 2, math.pi, 0)):
            figure = bpy.data.objects.new("Coach review", mesh)
            scene.collection.objects.link(figure)
            figure.location = ((col - 1) * width, 0, row * ROW_M + 0.055 - floor)
            figure.rotation_euler.z = angle
            figure.material_slots[0].link = "OBJECT"
            figure.material_slots[0].material = material

    lens = bpy.data.cameras.new("Coach trim review")
    camera = bpy.data.objects.new(lens.name, lens)
    scene.collection.objects.link(camera)
    camera.location = (0, -6, ROW_M * 1.5)
    camera.rotation_euler = Vector((0, 1, 0)).to_track_quat("-Z", "Y").to_euler()
    lens.type = "ORTHO"
    lens.ortho_scale = ROW_M * 3
    scene.camera = camera
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 12
    scene.cycles.use_denoising = False
    scene.render.threads_mode = "FIXED"
    scene.render.threads = 2
    scene.render.film_transparent = True
    scene.render.resolution_x = TILE_W * 3
    scene.render.resolution_y = TILE_H * 3
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "None"
    scene.view_settings.exposure = 0
    scene.view_settings.gamma = 1
    scene.render.filepath = str(work / "views.png")
    bpy.ops.render.render(write_still=True)


def review_sheet(body, work):
    from PIL import Image, ImageDraw

    frames = Image.open(work / "views.png").convert("RGBA")
    left, top = 84, 99
    sheet = Image.new("RGB", (left + frames.width + 12, top + frames.height + 12), (22, 30, 43))
    draw = ImageDraw.Draw(sheet)
    title = "Coach A · Tracksuit" if body == "Coach_A" else "Coach B · Polo and trousers"
    label(draw, (22, 18), title, 26)
    for col, (name, _, _) in enumerate(PALETTES):
        label(draw, (left + (col + 0.5) * TILE_W, 73), name, 20, anchor="mm")
    for row, view in enumerate(("Front", "Back", "Side")):
        y = top + row * TILE_H
        label(draw, (left // 2, y + TILE_H // 2), view, 17, anchor="mm")
        for col in range(3):
            x = left + col * TILE_W
            draw.rectangle((x, y, x + TILE_W - 4, y + TILE_H - 4), fill=(38, 51, 65))
            tile = frames.crop((col * TILE_W, row * TILE_H, (col + 1) * TILE_W, (row + 1) * TILE_H))
            sheet.paste(tile, (x, y), tile)
    sheet.save(work / f"{body}_Trim_Review.png")


def blender_job(body, stage, work):
    cmd = [
        str(BLENDER), "-b", str(ROOT / f"{body}.blend"), "-noaudio", "-t", "2",
        "--python-exit-code", "1", "-P", str(Path(__file__).resolve()),
        "--", "--worker", stage, body, str(work),
    ]
    log_path = work / f"{stage}.log"
    env = dict(os.environ, PYTHONDONTWRITEBYTECODE="1")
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
    return {"body": body, "stage": stage, "exit_code": code}


def driver():
    REVIEW.mkdir(parents=True, exist_ok=True)
    lock = os.open(REVIEW, os.O_RDONLY)
    try:
        fcntl.flock(lock, fcntl.LOCK_EX)
        with tempfile.TemporaryDirectory(prefix="art023_", dir=ROOT / "work") as folder:
            staging = Path(folder)
            report = {
                "texture": {"size": [SIZE, SIZE], "encoding": "linear 8-bit greyscale"},
                "notes": [
                    "Coverage is the sum of linear trim weights divided by the original cloth mask area.",
                    "Five-by-five UV subsampling preserves antialiasing. Dilation copies the nearest island texel up to four pixels into unused UV space inside the supplied cloth mask.",
                    "Upper-body trims only, as approved. The existing cloth masks cover the jacket and polo. The neutral trouser stripes displayed in the review are baked into the original atlases.",
                    "Stacked cloth samples with conflicting trim votes are cleared to avoid painting unrelated faces.",
                ],
                "bodies": {},
                "blender_processes": [],
            }
            for body in COACHES:
                work = staging / body
                work.mkdir()
                report["blender_processes"].append(blender_job(body, "extract", work))
                report["bodies"][body] = bake(body, work)
                review_textures(body, work)
                report["blender_processes"].append(blender_job(body, "render", work))
                review_sheet(body, work)
            for body in COACHES:
                work = staging / body
                target = asset(body, "TrimMask")
                (work / target.name).replace(target)
                for name in (f"{body}_UV_Overlay.png", f"{body}_Trim_Review.png"):
                    (work / name).replace(REVIEW / name)
            json_write(EXPORT / "trims_art023.json", report)
    finally:
        os.close(lock)


if __name__ == "__main__":
    if "--worker" in sys.argv:
        stage, body, folder = sys.argv[sys.argv.index("--worker") + 1:]
        status = 0
        try:
            {"extract": extract, "render": render}[stage](body, Path(folder))
        except Exception:
            traceback.print_exc()
            status = 1
        finally:
            # Portable add-ons can block during normal Blender shutdown.
            sys.stdout.flush()
            sys.stderr.flush()
            os._exit(status)
    else:
        argparse.ArgumentParser(description=__doc__).parse_args()
        driver()
