"""Package the installed OFL fonts and make a static Medium from Regular."""

from ctypes import CDLL, POINTER, Structure, c_long, c_short, c_ubyte, c_int, byref
from ctypes.util import find_library
from pathlib import Path

from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib import TTFont

NOTO = Path("/usr/share/fonts/truetype/noto")
COPYRIGHT = Path("/usr/share/doc/fonts-noto-core/copyright")
FAMILY = "Noto Sans"
FACES = ("Regular", "Medium", "Bold")


class Vector(Structure):
    _fields_ = [("x", c_long), ("y", c_long)]


class Outline(Structure):
    _fields_ = [
        ("n_contours", c_short), ("n_points", c_short), ("points", POINTER(Vector)),
        ("tags", POINTER(c_ubyte)), ("contours", POINTER(c_short)), ("flags", c_int),
    ]


def make_medium(font):
    freetype = CDLL(find_library("freetype"))
    embolden = freetype.FT_Outline_EmboldenXY
    embolden.argtypes = [POINTER(Outline), c_long, c_long]
    embolden.restype = c_int

    glyf = font["glyf"]
    glyf.removeHinting()
    # Expand the quadratic outlines by 22 units on a 1000 UPM grid.
    # Keep composite structure and shaping tables from the installed face.
    for name in font.getGlyphOrder():
        glyph = glyf[name]
        if glyph.numberOfContours <= 0:
            continue
        points = (Vector * len(glyph.coordinates))(
            *(Vector(x, y) for x, y in glyph.coordinates)
        )
        tags = (c_ubyte * len(points))(*(flag & 1 for flag in glyph.flags))
        ends = (c_short * glyph.numberOfContours)(*glyph.endPtsOfContours)
        outline = Outline(glyph.numberOfContours, len(points), points, tags, ends, 0)
        if embolden(byref(outline), 22, 18):
            raise ValueError("FreeType could not embolden the Noto Sans contour.")
        for index, point in enumerate(points):
            glyph.coordinates[index] = (point.x, point.y - 5)

    for name in font.getGlyphOrder():
        glyph = glyf[name]
        if glyph.numberOfContours:
            glyph.recalcBounds(glyf)
            advance = font["hmtx"][name][0]
            font["hmtx"][name] = (advance + 12 if advance else 0, glyph.xMin)

    for table in ("fpgm", "prep", "cvt "):
        if table in font:
            del font[table]

    names = {
        1: "Noto Sans Medium", 2: "Regular",
        4: "Noto Sans Medium",
        6: "NotoSans-Medium", 16: FAMILY, 17: "Medium",
    }
    naming = font["name"]
    platforms = {(record.platformID, record.platEncID, record.langID)
                 for record in naming.names if record.nameID == 1}
    for name_id, label in names.items():
        naming.removeNames(nameID=name_id)
        for platform in sorted(platforms):
            naming.setName(label, name_id, *platform)

    font["OS/2"].usWeightClass = 500


def add_ui_signs(font):
    # The distro Noto Sans Latin face omits U+2212 and U+2192.
    # Match the width, centerline and weight of the face's plus sign.
    glyphs = font["glyf"]
    plus = glyphs[font.getBestCmap()[ord("+")]]
    _, top = plus.coordinates[0]
    _, bottom = plus.coordinates[2]
    near = min(x for x, _ in plus.coordinates)
    far = max(x for x, _ in plus.coordinates)
    advance = font["hmtx"]["plus"][0]
    middle = (top + bottom) // 2
    stroke = round((top - bottom) * .70)
    tip = far + 128
    signs = {
        0x2212: ("minus", advance, [
            (near, top), (far, top), (far, bottom), (near, bottom)
        ]),
        0x2192: ("arrowright", advance + 128, [
            (near, top), (tip - 136, top), (tip - 257, middle + 156),
            (tip - 257 + stroke, middle + 156 + stroke), (tip, middle),
            (tip - 257 + stroke, middle - 156 - stroke), (tip - 257, middle - 156),
            (tip - 136, bottom), (near, bottom),
        ]),
    }
    for code, (name, width, points) in signs.items():
        if code in font.getBestCmap():
            continue
        pen = TTGlyphPen(None)
        pen.moveTo(points[0])
        for point in points[1:]:
            pen.lineTo(point)
        pen.closePath()
        glyphs[name] = pen.glyph()
        font["hmtx"][name] = (width, near)
        for table in font["cmap"].tables:
            if table.isUnicode():
                table.cmap[code] = name
    # Add deterministic PostScript glyph names to the existing shared glyph order.
    font.setGlyphOrder(glyphs.glyphOrder.copy())


def package(folder):
    copyright = COPYRIGHT.read_text(encoding="utf-8")
    if "This Font Software is licensed under the SIL Open Font License,\n Version 1.1." not in copyright:
        raise ValueError("Distro copyright did not confirm SIL OFL 1.1.")
    license_body = copyright.split("\nLicense: OFL-1.1\n PREAMBLE\n")[1].split("\n\nLicense:")[0]
    lines = ["PREAMBLE", *[line[1:] if line != " ." else "" for line in license_body.splitlines()]]
    header = ("Copyright 2015 Google LLC. All Rights Reserved.\n\n"
              "SIL OPEN FONT LICENSE Version 1.1 - 26 February 2007\n\n")
    (folder / "LICENSE.txt").write_text(header + "\n".join(lines) + "\n", encoding="utf-8")

    for style in FACES:
        source_style = "Bold" if style == "Bold" else "Regular"
        source = NOTO / f"NotoSans-{source_style}.ttf"
        with TTFont(source, recalcTimestamp=False) as font:
            name = font["name"]
            if "SIL Open Font License, Version 1.1" not in name.getDebugName(13):
                raise ValueError(f"{source} has an unexpected license.")
            if name.getDebugName(1) != FAMILY or "fvar" in font:
                raise ValueError(f"{source} is not the expected static Noto Sans face.")
            if style == "Medium":
                make_medium(font)
            add_ui_signs(font)
            if "DSIG" in font:
                del font["DSIG"]

            for record in name.names:
                if record.nameID == 3:
                    record.string = f"2.004;Trainoro;NotoSans-{style}"
                elif record.nameID == 5:
                    record.string = "Version 2.004; Trainoro UI 1"

            target = folder / f"NotoSans-{style}.ttf"
            font.save(target)
        with TTFont(target) as font:
            expected_weight = {"Regular": 400, "Medium": 500, "Bold": 700}[style]
            if "fvar" in font or font["OS/2"].usWeightClass != expected_weight:
                raise ValueError(f"{target.name} has an unexpected weight or variation table.")
            if not {0x2212, 0x2192} <= font.getBestCmap().keys():
                raise ValueError(f"{target.name} is missing the UI signs.")

    (folder / "README.md").write_text(f"""# Noto Sans

Based on version 2.004 from the installed distro fonts
`{NOTO}/NotoSans-Regular.ttf` and
`{NOTO}/NotoSans-Bold.ttf`. The installed copyright notice and font metadata
specify no Reserved Font Name.

The three static faces include two kit-drawn glyphs for the game's strings, the
true minus sign U+2212 and right arrow U+2192. Regular and Bold retain the distro
outlines for all original glyphs. Medium is derived from Regular and uses weight
class 500. The build thickens its outlines with FreeType, adjusts advances and
removes Regular's size-specific hinting from the modified face. It retains the
installed font's character map and shaping tables alongside the two added glyphs.

The open counters, distinguishable digits and clear punctuation work for dense
money and day readouts, including the 18 px lines in the specimen.

All three files are SIL Open Font License 1.1. The source faces confirm it in
their license metadata, and the distribution terms are in
`{COPYRIGHT}`. The bundled notice and terms are in LICENSE.txt.
""", encoding="utf-8")
