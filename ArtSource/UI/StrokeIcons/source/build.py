"""Rebuild ART-016 with Python 3, PyGObject + librsvg 2, Pillow and DejaVu Sans."""

import json
from pathlib import Path
from xml.etree import ElementTree

import gi
from PIL import Image, ImageDraw, ImageFont

gi.require_version("Rsvg", "2.0")
from gi.repository import Rsvg

SOURCE = Path(__file__).resolve().parent
OUTPUT = SOURCE.parent
SIZE = 256
MARGIN = 16
PALETTE = {(255, 255, 255): "#FFFFFF", (255, 148, 38): "#FF9426"}
BACKGROUNDS = (("Button blue", "#2E73E0"), ("Dark panel", "#12171F"))
GROUPS = (
    ("Strokes", "stroke", ("Push", "Flick", "Loop", "Block", "Drive", "Smash")),
    ("Serves", "serve", ("Pendulum backspin", "Tomahawk", "No spin", "Fast long")),
)


def render_svg(path):
    root = ElementTree.parse(path).getroot()
    allowed = {"svg", "g", "path", "circle"}
    for element in root.iter():
        if element.tag.rsplit("}", 1)[-1] not in allowed:
            raise ValueError(f"{path.name}: unexpected SVG element {element.tag}")
        for attribute in ("fill", "stroke"):
            colour = element.get(attribute, "none")
            if colour != "none" and colour not in PALETTE.values():
                raise ValueError(f"{path.name}: unexpected SVG colour {colour}")
        if "stroke" in element.attrib and float(element.get("stroke-width", 1)) < 10:
            raise ValueError(f"{path.name}: stroke width below 10 px")

    pixbuf = Rsvg.Handle.new_from_file(str(path)).get_pixbuf()
    if (pixbuf.get_width(), pixbuf.get_height()) != (SIZE, SIZE) or not pixbuf.get_has_alpha():
        raise ValueError(f"{path.name}: expected a {SIZE} px RGBA image")
    rendered = Image.frombytes("RGBA", (SIZE, SIZE), pixbuf.get_pixels(),
                               "raw", "RGBA", pixbuf.get_rowstride())
    # Premultiplied rasterization can round the RGB of translucent edge pixels.
    # Snap the exported RGB back to the SVG swatches while keeping edge coverage.
    image = Image.new("RGBA", rendered.size)
    pixels = []
    for red, green, blue, alpha in rendered.getdata():
        if alpha == 0:
            pixels.append((0, 0, 0, 0))
        else:
            colour = min(PALETTE, key=lambda swatch: sum(
                (channel - target) ** 2 for channel, target in zip((red, green, blue), swatch)
            ))
            pixels.append((*colour, alpha))
    image.putdata(pixels)
    return image


def check_png(path):
    with Image.open(path) as png:
        png.load()
        alpha = png.getchannel("A")
        bounds = alpha.getbbox()
        colors = {pixel[:3] for pixel in png.getdata() if pixel[3]}
        if (
            png.format != "PNG"
            or png.mode != "RGBA"
            or png.size != (SIZE, SIZE)
            or alpha.getextrema() != (0, 255)
            or min(bounds[0], bounds[1], SIZE - bounds[2], SIZE - bounds[3]) < MARGIN
            or not colors <= PALETTE.keys()
        ):
            raise ValueError(f"{path.name}: raster check failed")
        return {
            "file": path.name,
            "size_px": list(png.size),
            "size_bytes": path.stat().st_size,
            "has_alpha": True,
            "alpha_bounds_px": list(bounds),
            "colours_used": [PALETTE[color] for color in PALETTE if color in colors],
        }


def contact_sheet(groups):
    sheet = Image.new("RGB", (1680, 1664), "#181F2B")
    draw = ImageDraw.Draw(sheet)

    def label(x, y, value, size=17, *, bold=False, colour="#EAF0F8", anchor="lt"):
        face = "DejaVuSans-Bold.ttf" if bold else "DejaVuSans.ttf"
        draw.text((x, y), value, font=ImageFont.truetype(face, size), fill=colour, anchor=anchor)

    def tile(x, y, icon, size, background):
        draw.rectangle((x - 1, y - 1, x + size, y + size), fill="#526075")
        draw.rectangle((x, y, x + size - 1, y + size - 1), fill=background)
        sprite = icon if size == SIZE else icon.resize((size, size), Image.Resampling.LANCZOS)
        sheet.paste(sprite, (x, y), sprite)

    label(32, 24, "Stroke and serve icons", 32, bold=True)
    label(1648, 36, "ART-016  /  TRAINORO TTC", 15, anchor="rt", colour="#AFBED2")

    for index, (theme, color) in enumerate(BACKGROUNDS):
        origin = 32 + index * 816
        draw.rounded_rectangle((origin, 80, origin + 800, 316), 12, fill="#212B3A")
        label(origin + 16, 94, f"64 px  /  {theme}", 19, bold=True)
        for group_index, (_, entries) in enumerate(groups):
            y = 124 + group_index * 96
            for column, (name, image) in enumerate(entries):
                center = origin + 78 + column * 128
                tile(center - 32, y, image, 64, color)
                label(center, y + 71, name, 12, anchor="mt")

        origin_y = 341 + index * 664
        label(32, origin_y, f"256 px  /  {theme}", 20, bold=True)
        for group_index, (group, entries) in enumerate(groups):
            y = origin_y + 54 + group_index * 298
            label(32, y - 19, group, 14, colour="#AFBED2")
            for column, (name, image) in enumerate(entries):
                x = 32 + column * 272
                tile(x, y, image, SIZE, color)
                label(x + 128, y + 264, name, 16, anchor="mt")

    review = OUTPUT / "review"
    review.mkdir(exist_ok=True)
    sheet.save(review / "contact_sheet.png", optimize=True)


def main():
    checks = []
    groups = []
    for group, prefix, names in GROUPS:
        entries = []
        for name in names:
            stem = f"icon_{prefix}_{name.lower().replace(' ', '_')}"
            image = render_svg(SOURCE / f"{stem}.svg")
            target = OUTPUT / f"{stem}.png"
            image.save(target, optimize=True)
            checks.append(check_png(target))
            entries.append((name, image))
        groups.append((group, entries))

    contact_sheet(groups)
    (OUTPUT / "checks.json").write_text(json.dumps(checks, indent=2) + "\n", encoding="utf-8")
    print(f"Verified {len(checks)} RGBA PNGs and built the contact sheet.")


if __name__ == "__main__":
    main()
