#!/usr/bin/env python3
"""Build ART-019 with Python 3, PyGObject + librsvg 2, Pillow and fontTools."""

import json
import sys
from pathlib import Path
from xml.etree import ElementTree

import gi
from PIL import Image, ImageChops, ImageColor, ImageDraw, ImageFilter

sys.dont_write_bytecode = True

from drawings import DRAWINGS, ORANGE, WHITE, svg
from font_assets import package
from previews import render_previews

gi.require_version("Rsvg", "2.0")
from gi.repository import Rsvg

KIT = Path(__file__).resolve().parents[1]
UI = KIT.parent
REPO = KIT.parents[2]
SIZE = 128
MARGIN = 10
SWATCHES = {ImageColor.getrgb(color): color for color in (WHITE, ORANGE)}
SCALE = 4

# Frame records are width, height, radius and Unity borders (left, bottom, right, top).
FRAMES = {
    "panel": (128, 128, 24, (25, 25, 25, 25)),
    "panel_header": (128, 64, 24, (24, 0, 24, 24)),
    "card": (96, 96, 18, (18, 18, 18, 18)),
    "button": (96, 96, 18, (18, 18, 18, 18)),
    "button_outline": (96, 96, 18, (18, 18, 18, 18)),
    "pill": (96, 48, 24, (24, 24, 24, 24)),
    "circle": (96, 96, 48, (48, 48, 48, 48)),
    "field": (96, 64, 12, (12, 12, 12, 12)),
    "bar_track": (64, 24, 12, (12, 12, 12, 12)),
    "bar_fill": (64, 24, 12, (12, 12, 12, 12)),
    "toast": (128, 64, 32, (32, 32, 32, 32)),
    "shadow": (128, 128, 24, (56, 56, 56, 56)),
    "divider": (8, 2, 0, (1, 0, 1, 0)),
    "focus_ring": (96, 96, 18, (18, 18, 18, 18)),
}


def dump(path, value):
    path.write_text(json.dumps(value, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def with_alpha(mask, colour):
    image = Image.new("RGBA", mask.size, colour)
    image.putalpha(mask)
    return image


def rounded_mask(size, radius, inset=0, square_bottom=False):
    width, height = (value * SCALE for value in size)
    inset *= SCALE
    mask = Image.new("L", (width, height))
    draw = ImageDraw.Draw(mask)
    box = (inset, inset, width - inset - 1, height - inset - 1)
    if radius:
        draw.rounded_rectangle(box, radius * SCALE, fill=255)
    else:
        draw.rectangle(box, fill=255)
    if square_bottom:
        draw.rectangle((inset, height - radius * SCALE, box[2], box[3]), fill=255)
    return mask


def build_frame(name, size, radius):
    if name == "shadow":
        mask = rounded_mask(size, radius, inset=32).filter(ImageFilter.GaussianBlur(16 * SCALE))
        # Fade the cropped Gaussian tail to transparent at the texture boundary.
        # The main penumbra retains its 16 px blur and 24 px silhouette corners.
        width, height = mask.size
        fade = Image.new("L", mask.size)
        draw = ImageDraw.Draw(fade)
        steps = 8 * SCALE
        for distance in range(steps):
            amount = (distance / (steps - 1)) ** 2
            draw.rectangle((distance, distance, width - distance - 1, height - distance - 1),
                           fill=round(255 * amount))
        mask = ImageChops.multiply(mask, fade)
        peak = mask.getextrema()[1]
        mask = mask.point(lambda alpha: min(89, round(alpha * 89 / peak)))
    else:
        mask = rounded_mask(size, radius, square_bottom=name == "panel_header")
        if name in {"button_outline", "focus_ring"}:
            stroke = 3 if name == "button_outline" else 4
            hole = rounded_mask(size, radius - stroke, inset=stroke)
            mask = ImageChops.subtract(mask, hole)
        elif name == "panel":
            edge = ImageChops.subtract(mask, rounded_mask(size, radius - 1, inset=1))
            base = mask.point(lambda alpha: round(alpha * 0.92))
            highlight = edge.point(lambda alpha: round(alpha * 0.12))
            mask = ImageChops.screen(base, highlight)

    alpha = mask.resize(size, Image.Resampling.BOX)
    return with_alpha(alpha, "#000000" if name == "shadow" else WHITE)


def render_svg(path):
    # Same librsvg -> Pillow path as ART-016 / ART-017, with coverage-aware palette snapping.
    allowed = {"svg", "g", "path", "circle"}
    for node in ElementTree.parse(path).getroot().iter():
        if node.tag.rsplit("}", 1)[-1] not in allowed:
            raise ValueError(f"{path.name} has an unexpected element {node.tag}.")
        for attribute in ("stroke", "fill"):
            if node.get(attribute, "none") not in {"none", WHITE, ORANGE}:
                raise ValueError(f"{path.name} has an unexpected {attribute}.")
        if node.get("stroke", "none") != "none" and node.get("stroke-width") != "8":
            raise ValueError(f"{path.name} must use an 8 px stroke.")

    pixbuf = Rsvg.Handle.new_from_file(str(path)).get_pixbuf()
    if (pixbuf.get_width(), pixbuf.get_height()) != (SIZE, SIZE) or not pixbuf.get_has_alpha():
        raise ValueError(f"{path.name} did not rasterize to {SIZE} px RGBA.")
    rendered = Image.frombytes("RGBA", (SIZE, SIZE), pixbuf.get_pixels(),
                               "raw", "RGBA", pixbuf.get_rowstride())
    image = Image.new("RGBA", rendered.size)
    pixels = []
    for red, green, blue, alpha in rendered.getdata():
        if alpha == 0:
            pixels.append((0, 0, 0, 0))
        else:
            rgb = min(SWATCHES, key=lambda swatch: sum(
                (value - target) ** 2 for value, target in zip((red, green, blue), swatch)
            ))
            pixels.append((*rgb, alpha))
    image.putdata(pixels)
    return image


def png_check(path, expected, *, colors=None, border=None, alpha_range=None, margin=0):
    with Image.open(path) as image:
        if image.format != "PNG" or image.size != expected:
            raise ValueError(f"{path.name}: expected a {expected} PNG.")
        has_alpha = "A" in image.getbands()
        rgba = image.convert("RGBA")
        alpha = rgba.getchannel("A")
        width, height = image.size
        x0, y0, x1, y1 = bounds = alpha.getbbox()
        margins = (x0, height - y1, width - x1, y0)
        visible_colors = sorted({f"#{r:02X}{g:02X}{b:02X}"
                                 for r, g, b, a in rgba.getdata() if a})
        measured_alpha = alpha.getextrema()
        if (alpha_range is not None and (not has_alpha or alpha_range != measured_alpha)
                or min(margins) < margin or (colors is not None and set(visible_colors) != colors)):
            raise ValueError(f"{path.name}: unexpected alpha {measured_alpha}, "
                             f"margins {margins} or colours {visible_colors}.")
        record = {
            "file": path.relative_to(KIT).as_posix(), "size_px": list(image.size),
            "size_bytes": path.stat().st_size, "mode": image.mode, "has_alpha": has_alpha,
            "alpha_min_max": list(measured_alpha), "alpha_bounds_px": list(bounds),
            "minimum_transparent_margin_px": min(margins),
            "colour_count": len(visible_colors),
        }
        if colors is not None:
            record["colours_used"] = visible_colors
        else:
            # Preview artwork can have thousands of colours. Record every swatch and its count.
            record["colours_used"] = " ".join(visible_colors)
        if border is not None:
            limits = (width // 2, height // 2, width // 2, height // 2)
            record["slice_border_px"] = list(border)
            record["slice_borders_at_most_half"] = all(0 <= value <= limit
                                                       for value, limit in zip(border, limits))
            if not record["slice_borders_at_most_half"]:
                raise ValueError(f"{path.name}: a slice border exceeds half the image size.")
        return record


def check_frame_structure(frames):
    for name in ("panel", "card", "button", "pill", "circle", "field", "bar_track", "bar_fill",
                 "toast", "shadow", "focus_ring", "button_outline"):
        alpha = frames[name].getchannel("A")
        if alpha.getpixel((0, 0)):
            raise ValueError(f"{name}: rounded corner has visible pixels at the canvas corner.")
    header = frames["panel_header"].getchannel("A")
    if header.getpixel((0, 0)) or header.getpixel((0, header.height - 1)) != 255:
        raise ValueError("Panel header corners do not match the top-round/bottom-square spec.")
    panel = frames["panel"].getchannel("A")
    if panel.getpixel((64, 0)) <= panel.getpixel((64, 64)):
        raise ValueError("The panel's top inner edge must be lighter than its center.")
    for name in ("button_outline", "focus_ring"):
        alpha = frames[name].getchannel("A")
        if alpha.getpixel((48, 48)):
            raise ValueError(f"{name}: ring center is not hollow.")


def main():
    for directory in ("frames", "icons", "font", "review"):
        (KIT / directory).mkdir(exist_ok=True)
    package(KIT / "font")
    checks = []
    slices = {}
    frames = {}
    for name, (width, height, radius, border) in FRAMES.items():
        size = (width, height)
        frame = frames[name] = build_frame(name, size, radius)
        path = KIT / "frames" / f"{name}.png"
        frame.save(path, optimize=True)
        slices[path.name] = dict(zip(("left", "bottom", "right", "top"), border))
        limits = {"panel": (0, 238), "shadow": (0, 89), "divider": (255, 255)}
        checks.append(png_check(path, size, border=border, alpha_range=limits.get(name, (0, 255)),
                                colors={"#000000" if name == "shadow" else WHITE}))
    check_frame_structure(frames)
    dump(KIT / "frames" / "slices.json", slices)

    icons = {}
    for name, drawing in DRAWINGS.items():
        source = KIT / "icons" / f"icon_{name}.svg"
        source.write_text(svg(drawing), encoding="utf-8")
        icon = icons[name] = render_svg(source)
        path = source.with_suffix(".png")
        icon.save(path, optimize=True)
        palette = {"warning": {ORANGE}, "play_tt": {WHITE, ORANGE}, "question": {WHITE, ORANGE}}
        checks.append(png_check(path, (SIZE, SIZE), alpha_range=(0, 255), margin=MARGIN,
                                colors=palette.get(name, {WHITE})))

    for path, size in render_previews(KIT, UI, REPO, frames, FRAMES, icons):
        checks.append(png_check(path, size))

    dump(KIT / "review" / "checks.json", {
        "passed": True, "frames": len(frames), "icons": len(icons), "pngs": checks,
    })
    print(f"Verified {len(frames)} frames, {len(icons)} icons and {len(checks)} PNGs.")


if __name__ == "__main__":
    main()
