"""Build the ART-020 textures, table UV exports, and review sheets.

Run with Python 3, Pillow, NumPy and SciPy:
    python3 build_equipment_wear.py --blender /path/to/blender
    python3 build_equipment_wear.py --blender /path/to/blender --review-only
The second form rebuilds the images and checks against the saved UVs.
"""
import argparse
import json
import os
from pathlib import Path
import subprocess
import tempfile

import numpy as np
from PIL import Image, ImageDraw, PngImagePlugin
from scipy.ndimage import distance_transform_edt, gaussian_filter

EQUIPMENT = Path(__file__).resolve().parents[1]
WEAR = EQUIPMENT / "WearTextures"
NET = EQUIPMENT / "NetTextures"
REVIEW = WEAR / "review"
SIZE = 512
PALETTE = ("#103A7A", "#B8BCC2", "#2A2E36")


def png(image, path, space="sRGB"):
    metadata = PngImagePlugin.PngInfo()
    if space == "sRGB":
        metadata.add(b"sRGB", b"\x00")
    else:
        metadata.add(b"gAMA", (100000).to_bytes(4, "big"))
    image.save(path, pnginfo=metadata, optimize=True)


def quantize(values):
    return np.clip(np.rint(values), 0, 255).astype(np.uint8)


def noise(rng, shape, blur):
    field = gaussian_filter(rng.standard_normal(shape), blur, mode="wrap")
    return field / field.std()


def stroke(x, y, cx, cy, angle, length, width, wave=0):
    """Draw a tapered bent abrasion on a torus, including across tile edges."""
    dx = (x - cx + SIZE / 2) % SIZE - SIZE / 2
    dy = (y - cy + SIZE / 2) % SIZE - SIZE / 2
    c, s = np.cos(angle), np.sin(angle)
    along, across = c * dx + s * dy, -s * dx + c * dy
    t = along / (length / 2)
    across -= wave * (t * t - .3)
    taper = np.maximum(0, 1 - t * t)
    return taper ** 1.4 * np.exp(-.5 * (across / (width * (.45 + .55 * taper))) ** 2)


def wear_maps():
    rng = np.random.default_rng(20201220)
    y, x = np.indices((SIZE, SIZE), dtype=np.float64) + .5
    grain = noise(rng, x.shape, .75)
    mottling = noise(rng, x.shape, 4)
    broad = noise(rng, x.shape, 21)
    dust = np.maximum(broad - .22, 0) * (1 + .21 * mottling)
    light = 128.7 + .30 * grain - 2.4 * dust
    heavy = 127.6 + .55 * grain - 5.3 * dust + .60 * mottling
    height = np.zeros_like(heavy)

    # Overlapping arcs at contact points, with sparse streaks elsewhere.
    contacts = [(18, 83, -.57), (145, 177, .40), (339, 86, -.24),
                (401, 329, .26), (184, 413, -.80), (505, 466, .63),
                (67, 335, 1.30), (349, 473, -.24), (273, 243, .40)]
    for index, (cx, cy, angle) in enumerate(contacts):
        for j in range(5 + index % 4):
            px, py = rng.normal((cx, cy), (23, 17))
            roll = angle + rng.normal(0, .13)
            mark = stroke(x, y, px, py, roll, rng.uniform(38, 148),
                          rng.uniform(1.7, 9.5), rng.uniform(-9, 9))
            mark *= np.clip(.85 + .25 * mottling + .11 * grain, .15, 1.2)
            tone = rng.uniform(9, 27) * (-1 if j % 3 == 0 else 1)
            heavy += tone * mark
            if index < 5 and j < 3:
                light += .72 * tone * mark

    # Hairline grooves and their lighter shoulders follow the same height field.
    for index in range(117):
        cx, cy = rng.uniform(0, SIZE, 2)
        angle = rng.choice([-.66, -.22, .45, 1.29]) + rng.normal(0, .18)
        length = rng.uniform(10, 87)
        width = rng.uniform(.39, 1.08)
        bend = rng.uniform(-2.2, 2.2)
        groove = stroke(x, y, cx, cy, angle, length, width, bend)
        shoulder = stroke(x, y, cx - np.sin(angle) * width, cy + np.cos(angle) * width,
                          angle, length, width, bend)
        scratch = (rng.uniform(14, 33) * shoulder - rng.uniform(18, 30) * groove)
        heavy += scratch
        if index < 31:
            light += .72 * scratch
        height -= (.20 if index < 31 else .12) * groove

    # Small irregular chips grouped around the most worn contact patches.
    for index in (0, 3, 5, 6, 8):
        cx, cy, angle = contacts[index]
        for j in range(16):
            px, py = rng.normal((cx, cy), (18, 13))
            chip = stroke(x, y, px, py, angle + rng.normal(0, .65),
                          rng.uniform(2.5, 17), rng.uniform(.45, 2.5))
            heavy += rng.uniform(23, 43) * chip * np.clip(.9 + .32 * grain, .35, 1.2)
            height -= .22 * chip

    height = gaussian_filter(height, .48, mode="wrap")
    # Image rows point down and texture V points up. Normals point out of the grooves.
    nx = (np.roll(height, 1, axis=1) - np.roll(height, -1, axis=1)) * .5
    ny = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * .5
    normals = np.stack((nx, ny, np.ones_like(nx)), axis=-1)
    normals /= np.linalg.norm(normals, axis=-1, keepdims=True)

    for name, field in (("light", light), ("heavy", heavy)):
        rgb = np.repeat(quantize(field)[..., None], 3, axis=-1)
        png(Image.fromarray(rgb), WEAR / f"wear_detail_{name}.png")
    png(Image.fromarray(quantize((normals * .5 + .5) * 255)),
        WEAR / "wear_detail_normal.png", "linear")


def net_maps():
    rng = np.random.default_rng(17020)
    w, h = 1024, 128
    y, x = np.indices((h, w), dtype=np.float64) + .5
    u = x / w
    pitch_x, pitch_y = w / 122, 12.55
    grain = noise(rng, (h, w), .55)
    texture = noise(rng, (h, w), (1.3, 6))
    cloth = 1.9 * np.cos(x * 2 * np.pi / 4) + 2.1 * np.cos(y * np.pi)
    for worn in (False, True):
        # Droop changes the visible silhouette and relaxes toward the anchored bottom.
        sag = 19 * np.sin(np.pi * u) ** 2 if worn else 0
        local_y = (y - sag) * 124.5 / (124.5 - sag)
        grid_x = x + (1.35 * np.sin(2 * np.pi * u) * np.sin(np.pi * local_y / 125)
                      if worn else 0)
        grid_y = local_y - 19.5
        col = np.rint(grid_x / pitch_x)
        row = np.rint(grid_y / pitch_y)
        dx = grid_x - col * pitch_x
        dy = grid_y - row * pitch_y
        vertical = np.abs(dx) < 1.07
        horizontal = np.abs(dy) < 1.13
        knots = (dx / 1.56) ** 2 + (dy / 1.57) ** 2 < 1
        mesh = vertical | horizontal | knots
        if worn:
            # Five cut yarns between knots, each with a small curled free end.
            for c, r, is_vertical, lean in ((21, 3, True, 2.5), (37, 6, False, -2.7),
                                             (61, 2, True, -2.9), (86, 5, True, 2.9),
                                             (104, 4, False, 2.8)):
                a, b = grid_x - c * pitch_x, grid_y - r * pitch_y
                if not is_vertical:
                    a, b = b, a
                pitch = pitch_y if is_vertical else pitch_x
                interval = (b > 1.55) & (b < pitch - 1.55)
                mesh &= ~(interval & (np.abs(a) < 1.6))
                t = np.clip((b - 1.55) / (pitch * .31), 0, 1)
                mesh |= (interval & (b < pitch * .46) & (np.abs(a - lean * t**1.6) < .75))
            # Three irregular snags, spanning a few adjacent openings.
            for c, r, rx, ry, phase in ((32.5, 3.5, 10.5, 12, 0),
                                         (56.2, 4.7, 16, 15, 1.2),
                                         (96.5, 6.4, 9.5, 10, 2.1)):
                hx, hy = (grid_x - c * pitch_x) / rx, (grid_y - r * pitch_y) / ry
                edge = 1 + .17 * np.sin(5 * np.arctan2(hy, hx) + phase)
                mesh &= hx**2 + hy**2 > edge**2
        top = 1.05
        if worn:
            fray = np.sin(u * np.pi) ** 2
            top = 1.05 + fray * (.71 * np.sin(x * .22) + .43 * np.sin(x * .71))
        tape = (local_y >= top) & (local_y < 15.0)
        luma = 43 + 4.0 * grain + 5.0 * knots + 3.0 * texture
        if worn:
            stain = np.zeros_like(y)
            for cx, cy, width, depth in ((118, 9, 28, 31), (267, 14, 33, 25),
                                          (511, 9, 56, 38), (674, 12, 17, 26),
                                          (827, 6, 44, 28), (926, 12, 19, 32)):
                dist = (x - cx + w / 2) % w - w / 2
                stain += depth * np.exp(-.5 * ((dist / width)**2 + ((local_y - cy) / 4)**2))
            tape_luma = 177 - stain + 6 * texture + 3 * grain + cloth
            luma += 6 * texture + 7
        else:
            tape_luma = 229 + 2.3 * grain + cloth
        tape_luma -= 15 * ((local_y < 2.5) | (local_y > 13.0))
        tape_luma += 8 * ((local_y > 3.0) & (local_y < 4.0))
        bottom_cord = (local_y >= 122.1) & (local_y < 124)
        mesh = (mesh & (local_y >= 15) & (local_y < 123.5)) | bottom_cord
        opaque = tape | mesh
        opaque[-4:, :] = False  # Transparent gutter for the four narrow box faces.
        mesh_rgb = luma[..., None] + np.array([-3, 0, 4])
        tape_rgb = tape_luma[..., None] + (np.array([3, 1, -3]) if worn else np.array([0, 1, 2]))
        rgb = quantize(np.where(tape[..., None], tape_rgb, mesh_rgb))
        # Dilate colour through holes for clean filtered/mipped alpha clip edges.
        # Triple only in U so nearest-colour lookup treats width as periodic.
        repeated = np.tile(opaque, (1, 3))
        nearest_y, nearest_x = distance_transform_edt(~repeated, return_distances=False,
                                                     return_indices=True)[:, :, w:2*w]
        rgb = rgb[nearest_y, nearest_x % w]
        rgba = np.dstack((rgb, opaque.astype(np.uint8) * 255))
        png(Image.fromarray(rgba), NET / ("net_worn.png" if worn else "net_new.png"))


# Original single-line lettering for the review labels. Each pair is an X/Y
# coordinate on a 4 × 6 grid and each space starts a separate pen stroke.
GLYPHS = {
    "A": "0612203246 1434", "B": "0006 003041423303 033343453606",
    "C": "41100105063645", "D": "06003041453606", "E": "40000646 0333",
    "F": "060040 0333", "G": "41010001050636454424", "H": "0006 4046 0343",
    "I": "0040 2026 0646", "J": "0040 402045360605", "K": "0006 400346",
    "L": "000646", "M": "0600234046", "N": "06004640", "O": "103041453606050110",
    "P": "06003041423303", "Q": "103041453606050110 2446", "R": "06003041423303 2346",
    "S": "4101000102234345360605", "T": "0040 2026", "U": "000506364540",
    "V": "002640", "W": "0016243640", "X": "0046 4006", "Y": "002340 2326",
    "Z": "00400646", "0": "103041453606050110", "1": "01102026 0646",
    "2": "0110304142030646", "3": "0010304142334345360605", "4": "30030444 4046",
    "5": "400003334345360605", "6": "410110020506364544330303",
    "7": "004016", "8": "1030414233030210 0333434536060503",
    "9": "4506364441100102233343", "#": "1026 3046 0242 0444",
    "/": "0640", "+": "0343 2125", "-": "0343", "°": "103041322110",
}


def caption(draw, xy, text, size, colour="#E3E6EB"):
    unit = size / 10
    left, top = xy
    for char in text.upper():
        for stroke in GLYPHS.get(char, "").split():
            points = [(round(left + int(x) * unit), round(top + int(y) * unit))
                      for x, y in zip(stroke[::2], stroke[1::2])]
            draw.line(points, fill=colour, width=max(1, round(unit * .84)), joint="curve")
        left += unit * (3.4 if char == " " else 5.7)


def to_linear(rgb):
    return np.where(rgb <= .04045, rgb / 12.92, ((rgb + .055) / 1.055) ** 2.4)


def wear_sheet():
    normal = np.asarray(Image.open(WEAR / "wear_detail_normal.png"), dtype=float) / 127.5 - 1
    sheet = Image.new("RGB", (976, 1900), "#1B2027")
    draw = ImageDraw.Draw(sheet)
    caption(draw, (40, 26), "EQUIPMENT WEAR", 32)
    caption(draw, (40, 76), "Stage 1  /  light wear", 22)
    caption(draw, (508, 76), "Stage 2  /  heavy wear", 22)
    for row, (base, label) in enumerate(zip(PALETTE, ("Blue table top", "Light grey metal", "Dark fabric"))):
        top = 113 + 475 * row
        caption(draw, (40, top), f"{label}  {base}", 18, "#C2CAD6")
        base_rgb = to_linear(np.array([int(base[i:i+2], 16) for i in (1, 3, 5)]) / 255)
        for stage, name in enumerate(("light", "heavy")):
            albedo = np.asarray(Image.open(WEAR / f"wear_detail_{name}.png"), dtype=float) / 128
            shading = 1 + (.47 + .33 * stage) * (normal[..., 0] - .65 * normal[..., 1])
            lit = np.clip(albedo * shading[..., None] * base_rgb, 0, 1)
            srgb = np.where(lit <= .0031308, 12.92 * lit, 1.055 * lit**(1/2.4) - .055)
            tile = np.tile(quantize(srgb * 255), (2, 2, 1))
            panel = Image.fromarray(tile).resize((428, 428), Image.Resampling.LANCZOS)
            sheet.paste(panel, (40 + 468 * stage, top + 32))
    caption(draw, (40, 1548), "NORMAL  /  OpenGL Y+", 20)
    caption(draw, (350, 1548), "RAKING LIGHT  /  scratch relief", 20)
    for x, tile in ((40, quantize((normal * .5 + .5) * 255)),
                    (350, quantize(128 + 360 * (normal[..., 0] - .65 * normal[..., 1])))):
        repeated = np.tile(tile, (2, 2, 1) if tile.ndim == 3 else (2, 2))
        sheet.paste(Image.fromarray(repeated).resize((276, 276), Image.Resampling.LANCZOS), (x, 1589))
    png(sheet, REVIEW / "wear_sheet.png")


def net_sheet(working):
    sheet = Image.new("RGB", (1688, 1024), "#1B2027")
    draw = ImageDraw.Draw(sheet)
    caption(draw, (32, 24), "CLUB TABLE NET", 32)
    caption(draw, (32, 76), "New", 22)
    caption(draw, (856, 76), "Worn", 22)
    for row, (view, label) in enumerate((("front", "FRONT"), ("angle", "30° VIEW"))):
        y = 112 + row * 452
        caption(draw, (32, y), label, 15, "#C2CAD6")
        for column, state in enumerate(("new", "worn")):
            with Image.open(working / f"{state}_{view}.png") as render:
                sheet.paste(render.convert("RGB"), (32 + column * 824, y + 26))
    png(sheet, REVIEW / "net_sheet.png")


def metrics(path):
    with path.open("rb") as stream:
        header = stream.read(26)
    assert header[:8] == b"\x89PNG\r\n\x1a\n" and header[12:16] == b"IHDR", path
    with Image.open(path) as image:
        pixels = np.asarray(image).astype(np.int16)
        info = image.info
        w, h = image.size
        alpha = pixels[..., 3] if image.mode == "RGBA" else None
        rgb = pixels[..., :3]
        y = rgb @ [.2126, .7152, .0722]
        stats = {"size_px": [w, h], "bytes": path.stat().st_size, "mode": image.mode,
                 "bits_per_channel": header[24],
                 "colour_space": "sRGB" if "srgb" in info else ("linear" if info.get("gamma") == 1 else "untagged"),
                 "mean_luminance_8bit_rec709_weights": round(y.mean(), 3),
                 "alpha": alpha is not None, "tiling": {}}
        if alpha is not None:
            stats["alpha_values"] = np.unique(alpha).tolist()
            stats["opaque_fraction"] = round(np.mean(alpha == 255), 5)
            stats["mean_opaque_luminance_8bit_rec709_weights"] = round(y[alpha == 255].mean(), 3)
        for axis, name in ((1, "U"), (0, "V")):
            first, last = (np.take(pixels, i, axis=axis) for i in (0, -1))
            delta = np.abs(first - last)
            channels = ("R", "G", "B", "A") if alpha is not None else ("R", "G", "B")
            intended = path.parent == WEAR or (path.parent == NET and axis == 1)
            stats["tiling"][name] = {
                "authored_periodic": intended,
                "edge_mean_absolute_difference_8bit": dict(zip(channels, delta.mean(axis=0).round(3).tolist())),
                "edge_max_absolute_difference_8bit": dict(zip(channels, delta.max(axis=0).tolist())),
                "interior_adjacent_mean_absolute_difference_8bit": dict(
                    zip(channels, np.abs(np.diff(pixels, axis=axis)).mean(axis=(0, 1)).round(3).tolist())),
            }
        return stats


def write_checks(checks):
    checks["files"] = {}
    detail_files = [WEAR / f"wear_detail_{kind}.png" for kind in ("light", "heavy", "normal")]
    net_files = [NET / f"net_{kind}.png" for kind in ("new", "worn")]
    for path in [*detail_files, *net_files, REVIEW / "wear_sheet.png", REVIEW / "net_sheet.png"]:
        record = metrics(path)
        assert record["bits_per_channel"] == 8, path
        if path in detail_files:
            assert record["size_px"] == [512, 512] and record["mode"] == "RGB", path
            assert record["colour_space"] == ("linear" if "normal" in path.stem else "sRGB"), path
        if path in detail_files[:2]:
            rgb = np.asarray(Image.open(path))
            assert np.array_equal(rgb[..., 0], rgb[..., 1]) and np.array_equal(rgb[..., 0], rgb[..., 2]), path
            assert 124 <= record["mean_luminance_8bit_rec709_weights"] <= 130, path
        if path in net_files:
            assert record["size_px"] == [1024, 128] and record["alpha_values"] == [0, 255], path
            assert record["colour_space"] == "sRGB", path
            assert record["tiling"]["U"]["edge_max_absolute_difference_8bit"]["A"] == 0, path
            assert not np.asarray(Image.open(path))[-4:, :, 3].any(), path
        checks["files"][str(path.relative_to(EQUIPMENT))] = record
    records = [checks["files"][str(path.relative_to(EQUIPMENT))] for path in detail_files[:2]]
    assert records[1]["mean_luminance_8bit_rec709_weights"] < records[0]["mean_luminance_8bit_rec709_weights"]
    checks["net_design"] = {"widthwise_mesh_cells": 122, "intentional_yarn_breaks": 5,
                            "enlarged_holes": 3, "nominal_center_sag_texels": 19,
                            "nominal_center_sag_mm": round(19 / 128 * 150.5, 2)}
    checks["review_detail_math"] = "Source code value / 128 as RGB multiplier in linear light. Shared normal shaded at reduced strength for stage 1."
    (REVIEW / "checks.json").write_text(json.dumps(checks, indent=2) + "\n")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--blender", required=True, type=Path)
    parser.add_argument("--review-only", action="store_true")
    args = parser.parse_args()
    for folder in (WEAR, NET, REVIEW):
        folder.mkdir(parents=True, exist_ok=True)
    wear_maps()
    net_maps()
    wear_sheet()
    with tempfile.TemporaryDirectory(prefix="trainoro-art020-") as directory:
        working = Path(directory)
        config = working / "blender_config"
        config.mkdir()
        subprocess.run([str(args.blender.resolve()), "-b", "-t", "8", "--python-exit-code", "1",
                        "-P", str(Path(__file__).with_name("equipment_wear_blender.py")),
                        "--", str(working), *(["--review-only"] if args.review_only else [])],
                       check=True, env={**os.environ, "BLENDER_USER_CONFIG": str(config)})
        net_sheet(working)
        checks = json.loads((working / "model_checks.json").read_text())
    write_checks(checks)


if __name__ == "__main__":
    main()
