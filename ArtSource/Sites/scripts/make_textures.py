"""Generate site base colours and texture reviews with Python 3, NumPy and Pillow."""
import argparse
import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

BASE = Path(__file__).resolve().parents[1]
SIZE = 512
Y, X = np.meshgrid(np.linspace(0, 1, SIZE), np.linspace(0, 1, SIZE), indexing="ij")
V = 1 - Y  # material V increases upward, while PNG rows run downward


def noise(rng, nx, ny=None):
    """Periodic value noise. Unequal cell counts give a directional grain."""
    ny = nx if ny is None else ny
    lattice = rng.uniform(-0.5, 0.5, (ny, nx))
    u, v = X * nx, Y * ny
    i, j = u.astype(int), v.astype(int)
    a, b = u - i, v - j
    a, b = a * a * (3 - 2 * a), b * b * (3 - 2 * b)
    return ((1 - b) * ((1 - a) * lattice[j % ny, i % nx] + a * lattice[j % ny, (i + 1) % nx])
            + b * ((1 - a) * lattice[(j + 1) % ny, i % nx] + a * lattice[(j + 1) % ny, (i + 1) % nx]))


def distance(value):
    return np.abs((value + 0.5) % 1 - 0.5)


def blend(a, b, weight):
    weight = np.asarray(weight)[..., None]
    return np.asarray(a) * (1 - weight) + np.asarray(b) * weight


def tint(colour, field):
    return np.asarray(colour) + np.asarray(field)[..., None]


def joint(gap_distance, width, softness=0.003):
    return np.clip((width - gap_distance) / softness + 0.5, 0, 1)


def brick(rng, colour, mortar, cols, rows, english=False, soldier=False, stone=False, flemish=False):
    row = np.floor(V * rows + 0.17).astype(int) % rows
    header = (row % 2 == 0) & english
    count = np.where(header, cols * 2, cols)
    vertical = (row >= rows - 3) & soldier
    stone_band = (row >= rows - 2) & stone
    count = np.where(vertical, cols * 3, np.where(stone_band, 5, count))
    qx = X * count + (row % 2) * 0.5
    lookup = rng.uniform(-0.067, 0.067, (rows, cols * 3 + 5))
    variation = lookup[row, qx.astype(int) % count]
    edge = np.minimum(distance(qx) / count, distance(V * rows + 0.17) / rows)
    if flemish:
        # A stretcher and a half-width header in each module. Alternate courses
        # put the header over the centre of the stretcher below it.
        module = X * cols + (row % 2) * 0.5
        header_limit = 2 / 3
        cell = 2 * (module.astype(int) % cols) + (module % 1 >= header_limit)
        variation = lookup[row, cell]
        variation -= 0.013 * (module % 1 >= header_limit)
        vertical_joint = np.minimum(distance(module), distance(module - header_limit)) / cols
        edge = np.minimum(vertical_joint, distance(V * rows + 0.17) / rows)
    # Omit the horizontal joints within the continuous two/three-row architectural courses.
    if soldier or stone:
        height = 3 if soldier else 2
        course_v = (V * rows + 0.17 - (rows - height)) % rows
        tall = vertical | stone_band
        edge = np.where(tall, np.minimum(distance(qx) / count, np.minimum(course_v, height - course_v) / rows), edge)
        variation = np.where(tall, lookup[-1, qx.astype(int) % count], variation)
    worn = noise(rng, 63, 72)
    fine = noise(rng, 231)
    mineral = noise(rng, 24)
    pigment = tint(colour, variation + 0.077 * worn + 0.067 * fine + 0.029 * mineral)
    if stone:
        soot = np.maximum(0, noise(rng, 9, 17) + 0.08)
        pigment -= soot[..., None] * np.array([0.11, 0.074, 0.06])
        pigment = np.where(stone_band[..., None],
                           tint((0.42, 0.38, 0.32), variation * 0.45 + 0.043 * fine), pigment)
    seam = joint(edge + 0.0016 * worn, 0.0024 if rows > 35 else 0.0031, 0.0019)
    return blend(pigment, tint(mortar, 0.08 * fine + 0.025 * worn), seam)


def willow_facade(rng, plinth_only=False):
    cream = tint((0.88, 0.84, 0.72), 0.018 * noise(rng, 23) + 0.037 * noise(rng, 234))
    base = tint((0.49, 0.44, 0.37), 0.06 * noise(rng, 27) + 0.071 * noise(rng, 190))
    base -= 0.065 * joint(distance(X * 4 + 0.2) / 4, 0.0028)[..., None]
    plinth = (V > 0.028) & (V < 0.205)
    if plinth_only:
        return blend(cream, base, joint(distance(V - 0.1165), 0.0885, 0.0025))
    timber = tint((0.43, 0.32, 0.23), 0.075 * noise(rng, 96, 7) + 0.046 * noise(rng, 19, 3))
    timber -= 0.08 * joint(distance((X - 0.66) * 16) / 16, 0.0019)[..., None]
    panel = (X > 0.66) & (X < 0.915) & (V > 0.24) & (V < 0.65)
    # Cream margin at both V ends joins seamlessly. Register V=0 at the base on the first strip.
    return np.where(plinth[..., None], base, np.where(panel[..., None], timber, cream))


def roof_tiles(rng, colour, cols, rows, clay):
    qy = Y * rows + 0.22
    row = qy.astype(int) % rows
    qx = X * cols + (row % 2) * 0.5
    variation = rng.uniform(-0.047, 0.047, (rows, cols))[row, qx.astype(int) % cols]
    detail = 0.08 * noise(rng, 126) + 0.055 * noise(rng, 245)
    horizontal_lap = joint(distance(qy) / rows, 0.0040 if clay else 0.0035, 0.003)
    sides = joint(distance(qx) / cols, 0.0025, 0.0028)
    finish = 0.022 * np.cos(qx * np.pi * 4) if clay else 0.028 * noise(rng, 41, 98)
    return tint(colour, variation + detail + finish - 0.090 * horizontal_lap - 0.059 * sides)


def timber_floor(rng, colour, boards, maple, courses=None):
    courses = (4 if maple else 3) if courses is None else courses
    qx = X * boards + 0.27
    board = qx.astype(int) % boards
    offset = rng.uniform(0, 1, boards)[board]
    qy = Y * courses + offset
    palette = rng.uniform(-0.038, 0.038, (boards, 4))
    variation = palette[board, qy.astype(int) % courses]
    streak = noise(rng, 148, 14) + 0.8 * noise(rng, 212, 41)
    grain = np.sin(np.pi * 2 * (X * 178 + 1.8 * noise(rng, 20, 6)))
    seam = joint(distance(qx) / boards, 0.0009, 0.0019)
    butt = joint(distance(qy) / courses, 0.001, 0.0019)
    wear = np.maximum(0, noise(rng, 13, 11)) * (0.03 if maple else 0.064)
    return tint(colour, variation + 0.023 * streak + grain * 0.006 + wear - 0.033 * seam - 0.021 * butt)


def panels(rng, colour, nx, ny, contrast):
    u, v = X * nx + 0.23, Y * ny + 0.27
    variation = rng.uniform(-0.022, 0.022, (ny, nx))[v.astype(int) % ny, u.astype(int) % nx]
    gap = np.minimum(distance(u) / nx, distance(v) / ny)
    seam = joint(gap, 0.0025, 0.0026)
    return tint(colour, variation + 0.032 * noise(rng, 220) + 0.017 * noise(rng, 35) - contrast * seam)


def concrete(rng, colour, boards=False):
    if not boards:
        return panels(rng, colour, 2, 1, 0.14)
    q = Y * 10 + 0.18
    course = rng.uniform(-0.026, 0.026, 10)[q.astype(int) % 10]
    field = course + 0.078 * noise(rng, 9, 143) + 0.061 * noise(rng, 238)
    field -= 0.074 * joint(distance(q) / 10, 0.00185, 0.002)
    field -= 0.073 * joint(distance(X + 0.22), 0.0021)
    dx = distance(X * 2 + 0.48) / 2
    dy = distance(Y * 2 + 0.19) / 2
    field -= 0.19 * joint(np.hypot(dx, dy), 0.006, 0.002)
    return tint(colour, field)


def membrane(rng, colour, runs, cross=0):
    field = 0.044 * noise(rng, 241) + 0.027 * noise(rng, 25)
    field -= 0.045 * joint(distance(Y * runs + 0.28) / runs, 0.003, 0.0024)
    if cross:
        offset = ((Y * runs + 0.28).astype(int) % runs) % 2 * 0.5
        field -= 0.027 * joint(distance(X * cross + offset) / cross, 0.0021)
    return tint(colour, field)


def metal_roof(rng):
    q = X * 8 + 0.18
    sheet = rng.uniform(-0.015, 0.016, 8)[q.astype(int) % 8]
    field = sheet + 0.019 * noise(rng, 181, 33) - 0.104 * joint(distance(q) / 8, 0.0022)
    field += 0.041 * joint(distance(q - 0.049) / 8, 0.0017)
    return tint((0.30, 0.31, 0.33), field)


def sports_floor(rng, colour, concrete_finish=False):
    field = 0.022 * noise(rng, 240) + 0.014 * noise(rng, 73) + 0.013 * noise(rng, 15)
    if concrete_finish:
        field -= 0.029 * joint(np.minimum(distance(X + 0.19), distance(Y + 0.22)), 0.0019)
        field += 0.012 * noise(rng, 34, 24)
    return tint(colour, field)


def aggregate(rng, colour, amplitude, nx, ny):
    pebbles = noise(rng, nx, ny)
    field = 0.038 * noise(rng, 35) + amplitude * pebbles + 0.066 * noise(rng, 241)
    field += np.maximum(pebbles - 0.22, 0) * amplitude * 0.5
    return tint(colour, field)


def glass(rng, mode):
    if mode == "pane":
        colour, frame, cols, split = (0.23, 0.32, 0.37), (0.34, 0.35, 0.34), 1, 0.035
    elif mode == "band":
        colour, frame, cols, split = (0.12, 0.16, 0.20), (0.32, 0.33, 0.34), 1, 0.035
    else:
        colour, frame, cols, split = (0.22, 0.30, 0.38), (0.39, 0.42, 0.43), 2, 0.023
    sky = 0.036 * np.cos(np.pi * 2 * (V * 0.999 + 0.17)) + 0.033 * noise(rng, 4, 3)
    if mode == "tower":
        sky += np.where(X < 0.5, 0.021, -0.019)
    sill = V < (0.12 if mode == "tower" else 0.061)
    high = V > (0.95 if mode == "tower" else 0.965)
    return np.where((sill | high | (distance(X * cols) < split))[..., None],
                    tint(frame, 0.031 * noise(rng, 128)), tint(colour, sky))


def field(rng, green=False):
    if green:
        grain = 0.048 * noise(rng, 220, 147) + 0.068 * noise(rng, 57, 48)
        return tint((0.33, 0.45, 0.20), grain + 0.079 * noise(rng, 7, 9))
    q = X * 22 + 0.22 * noise(rng, 15, 44)
    stubble = 0.098 * noise(rng, 129, 189) + 0.031 * noise(rng, 246)
    rows = 0.060 * np.cos(np.pi * 2 * q)
    return tint((0.66, 0.58, 0.30), stubble + rows + 0.063 * noise(rng, 9, 11))


def paving(rng):
    return panels(rng, (0.70, 0.68, 0.64), 4, 4, 0.165)


def knapped_flint(rng):
    """Periodic jittered cells give angular flint faces and small lime joints."""
    nx, ny = 22, 24
    u = X * nx + 0.17 * noise(rng, 35)
    v = V * ny + 0.17 * noise(rng, 38)
    i, j = np.floor(u).astype(int), np.floor(v).astype(int)
    centres = rng.uniform(0.19, 0.81, (ny, nx, 2))
    palette = np.array([(0.35, 0.35, 0.35), (0.45, 0.43, 0.40), (0.28, 0.30, 0.32),
                        (0.51, 0.48, 0.44), (0.37, 0.39, 0.41)])
    stones = palette[rng.integers(len(palette), size=(ny, nx))]
    nearest = np.full(X.shape, np.inf)
    second = nearest.copy()
    colour = np.zeros((*X.shape, 3))
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            col, row = (i + dx) % nx, (j + dy) % ny
            cx, cy = centres[row, col].transpose(2, 0, 1)
            squared = (u - i - dx - cx) ** 2 + (v - j - dy - cy) ** 2
            closer = squared < nearest
            colour = np.where(closer[..., None], stones[row, col], colour)
            second = np.where(closer, nearest, np.minimum(second, squared))
            nearest = np.minimum(squared, nearest)
    grain = 0.065 * noise(rng, 105) + 0.066 * noise(rng, 242)
    lime = joint(second - nearest, 0.115, 0.10)
    return blend(colour + grain[..., None], tint((0.52, 0.49, 0.43), grain * 0.50), lime)


def chapel_facade(rng):
    flint = knapped_flint(rng)
    red = brick(rng, (0.48, 0.25, 0.18), (0.57, 0.49, 0.40), 9, 28)
    course = np.floor(V * 28 + 0.17).astype(int) % 28
    pier = joint(distance(X), np.where(course % 2, 0.114, 0.059), 0.003)
    band = joint(distance(V + 0.17 / 28), 1 / 28, 0.003)
    return blend(flint, red, np.maximum(pier, band))


def drill_facade(rng):
    stock = brick(rng, (0.67, 0.56, 0.36), (0.60, 0.54, 0.44), 6, 27, flemish=True)
    red = brick(rng, (0.51, 0.26, 0.20), (0.59, 0.49, 0.41), 6, 27, flemish=True)
    for row in (4, 17, 21):
        stock = blend(stock, red, joint(distance(V - (row + 0.33) / 27), 0.5 / 27, 0.003))
    stone = panels(rng, (0.68, 0.65, 0.56), 4, 1, 0.068)
    return blend(stock, stone, joint(distance(V - 19.33 / 27), 0.82 / 27, 0.003))


def ashford_hall_facade(rng):
    clay = brick(rng, (0.50, 0.30, 0.24), (0.54, 0.47, 0.41), 14, 42)
    band = panels(rng, (0.61, 0.60, 0.56), 3, 1, 0.062)
    return blend(clay, band, joint(distance(V - 0.11), 0.059, 0.004))


def tram_facade(rng):
    buff = brick(rng, (0.75, 0.68, 0.55), (0.60, 0.56, 0.49), 13, 40, english=True)
    soot = np.maximum(0, noise(rng, 8, 11) + 0.17) * 0.14
    blue = brick(rng, (0.36, 0.39, 0.43), (0.46, 0.46, 0.44), 13, 40, english=True)
    pier = joint(distance(X), 0.075, 0.003)
    plinth = panels(rng, (0.50, 0.49, 0.44), 5, 1, 0.095)
    plinth += tint(0, 0.075 * noise(rng, 100, 54))
    return blend(blend(buff - soot[..., None], blue, pier), plinth,
                 joint(distance(V - 0.078), 0.062, 0.003))


def chapel_slate(rng):
    slate = roof_tiles(rng, (0.22, 0.24, 0.25), 10, 17, False)
    growth = np.clip((noise(rng, 9, 13) + 0.33 * noise(rng, 59, 68) - 0.15) * 0.52, 0, 0.26)
    return blend(slate, (0.36, 0.39, 0.23), growth)


def arena_membrane(rng):
    roof = membrane(rng, (0.61, 0.64, 0.65), 4)
    strip = joint(distance(X - 0.5), 0.087, 0.003)
    return blend(roof, panels(rng, (0.75, 0.79, 0.80), 1, 2, 0.032), strip)


def ashford_felt(rng):
    felt = membrane(rng, (0.155, 0.16, 0.165), 4, 2)
    felt += tint(0, 0.045 * noise(rng, 142, 135))
    upstand = joint(distance(X * 2 + 0.3) / 2, 0.012, 0.0025)
    return blend(felt, tint((0.30, 0.31, 0.32), 0.029 * noise(rng, 217)), upstand)


def tram_slate(rng):
    slate = roof_tiles(rng, (0.25, 0.27, 0.30), 10, 15, False)
    strip = joint(distance(V), 0.088, 0.004)
    glazing = panels(rng, (0.48, 0.53, 0.54), 5, 1, 0.057)
    return blend(slate, glazing, strip)


def tram_floor(rng, metres):
    concrete = sports_floor(rng, (0.72, 0.74, 0.76))
    concrete += tint(0, 0.019 * noise(rng, 85, 68))
    # The gauge is measured between the two painted-in steel centres.
    half_gauge = 1.435 / (2 * metres)
    rail = np.minimum(distance(X - 0.5 - half_gauge), distance(X - 0.5 + half_gauge))
    steel = joint(rail, 0.021 / metres, 0.012 / metres)
    return concrete - steel[..., None] * np.array([0.029, 0.031, 0.034])


# The explicit spec is shared by the standalone texture build and the Blender review material lookup.
def specs():
    return [
        ("Site_WillowGreen_Facade", "Site_WillowGreen_Facade", (2, 2), "Cream render, dark plinth and occasional vertical timber panels.", willow_facade),
        ("Site_WillowGreen_Roof", "Site_WillowGreen_Roof", (2, 2), "Warm clay roof tiles.", lambda r: roof_tiles(r, (0.46, 0.22, 0.15), 8, 8, True)),
        ("Site_WillowGreen_Floor", "Site_WillowGreen_Floor", (2, 2), "Worn warm strip wood, without court lines.", lambda r: timber_floor(r, (0.66, 0.46, 0.27), 15, False)),
        ("Site_Millbrook_Facade", "Site_Millbrook_Facade", (2, 2), "English-bond red brick with a soldier course.", lambda r: brick(r, (0.50, 0.21, 0.15), (0.53, 0.42, 0.34), 9, 28, english=True, soldier=True)),
        ("Site_Millbrook_Roof", "Site_Millbrook_Roof", (4, 4), "Grey roll membrane with staggered laps.", lambda r: membrane(r, (0.20, 0.20, 0.21), 4, 2)),
        ("Site_Millbrook_Floor", "Site_Millbrook_Floor", (4, 4), "Blue sports PVC without court lines.", lambda r: sports_floor(r, (0.12, 0.30, 0.55))),
        ("Site_Kingsmead_Facade", "Site_Kingsmead_Facade", (3, 3), "Light composite panels with thin joints.", lambda r: panels(r, (0.90, 0.91, 0.90), 3, 2, 0.14)),
        ("Site_Kingsmead_Roof", "Site_Kingsmead_Roof", (4, 4), "Grey standing-seam metal at 0.5 m pitch.", metal_roof),
        ("Site_Kingsmead_Floor", "Site_Kingsmead_Floor", (4, 4), "Light grey sports PVC without court lines.", lambda r: sports_floor(r, (0.60, 0.63, 0.66))),
        ("Site_Ashford_Facade", "Site_Ashford_Facade", (3, 3), "Board-marked concrete with tie holes.", lambda r: concrete(r, (0.62, 0.62, 0.60), True)),
        ("Site_Ashford_Roof", "Site_Ashford_Roof", (4, 4), "Fine grey gravel ballast.", lambda r: aggregate(r, (0.32, 0.32, 0.33), 0.24, 139, 128)),
        ("Site_Ashford_Floor", "Site_Ashford_Floor", (2, 2), "Narrow maple boards without court lines.", lambda r: timber_floor(r, (0.80, 0.60, 0.37), 24, True)),
        ("Site_Central_Facade", "Site_Central_Facade", (3, 3), "Dark weathered brick with soot and a stone band.", lambda r: brick(r, (0.40, 0.22, 0.16), (0.39, 0.33, 0.28), 14, 42, stone=True)),
        ("Site_Central_Roof", "Site_Central_Roof", (4, 4), "Dark bituminous membrane.", lambda r: membrane(r, (0.17, 0.17, 0.18), 3, 3)),
        ("Site_Central_Floor", "Site_Central_Floor", (4, 4), "Polished concrete with faint saw joints.", lambda r: sports_floor(r, (0.42, 0.44, 0.45), True)),
        ("Site_WindowFrame", "Site_WindowFrame", (1, 1), "Shared hall pane with a thin perimeter frame. Stretch once per pane.", lambda r: glass(r, "pane")),
        ("Land_BrickRed", "Land_BrickRed", (2, 2), "Red stretcher-bond brick.", lambda r: brick(r, (0.47, 0.20, 0.15), (0.48, 0.39, 0.32), 9, 28)),
        ("Land_BrickBrown", "Land_BrickBrown", (2, 2), "Brown stretcher-bond brick.", lambda r: brick(r, (0.40, 0.27, 0.19), (0.51, 0.44, 0.36), 9, 28)),
        ("Land_BrickYellow", "Land_BrickYellow", (2, 2), "Buff stretcher-bond brick.", lambda r: brick(r, (0.70, 0.59, 0.42), (0.59, 0.53, 0.45), 9, 28)),
        ("Land_Render", "Land_Render", (2, 2), "Warm off-white painted render.", lambda r: tint((0.86, 0.82, 0.73), 0.035 * noise(r, 19) + 0.06 * noise(r, 212))),
        ("Land_Concrete", "Land_Concrete", (3, 3), "Precast concrete panels with assembly joints.", lambda r: concrete(r, (0.66, 0.65, 0.62))),
        ("Land_PanelWhite", "Land_PanelWhite", (3, 3), "White enamel cladding modules.", lambda r: panels(r, (0.90, 0.90, 0.88), 4, 2, 0.113)),
        ("Land_WindowBand", "Land_Window", (1.5, 1.5), "Opaque glass band with a 1.5 m mullion pitch and a sill.", lambda r: glass(r, "band")),
        ("Land_TowerGlass", "Land_TowerGlass", (3, 3.6), "Curtain wall with 1.5 m mullion pitch and 3.6 m floor pitch.", lambda r: glass(r, "tower")),
        ("Land_RoofSlate", "Land_RoofSlate", (2, 2), "Blue-grey staggered slate.", lambda r: roof_tiles(r, (0.22, 0.23, 0.26), 6, 12, False)),
        ("Land_RoofTile", "Land_RoofTile", (2, 2), "Brown-red clay roof tiles.", lambda r: roof_tiles(r, (0.45, 0.22, 0.15), 8, 10, True)),
        ("Land_Gravel", "Land_Gravel", (4, 4), "Warm mixed gravel for parking and farmyards.", lambda r: aggregate(r, (0.62, 0.58, 0.50), 0.29, 65, 74)),
        ("Land_Field", "Land_Field", (8, 8), "Muted wheat stubble in cultivation rows.", lambda r: field(r)),
        ("Land_FieldGreen", "Land_FieldGreen", (8, 8), "Mixed pasture with short grass.", lambda r: field(r, True)),
        ("Land_Paving", "Land_Paving", (2.4, 2.4), "Light grey 0.6 m paving slabs.", paving),
    ]


def art008_specs():
    return [
        ("Site_WillowChapel_Facade", "Site_WillowChapel_Facade", (2, 2), "Knapped flint in lime mortar with red brick quoins and bands.", chapel_facade),
        ("Site_WillowChapel_Roof", "Site_WillowChapel_Roof", (2, 2), "Small dark slate with muted moss.", chapel_slate),
        ("Site_WillowChapel_Floor", "Site_WillowChapel_Floor", (2, 2), "Dark old pine in 200 mm boards.", lambda r: timber_floor(r, (0.59, 0.43, 0.30), 10, False, courses=1)),
        ("Site_MillbrookDrill_Facade", "Site_MillbrookDrill_Facade", (2, 2), "Flemish-bond yellow stock brick with red bands and a stone string course.", drill_facade),
        ("Site_MillbrookDrill_Roof", "Site_MillbrookDrill_Roof", (2, 2), "Blue-grey Welsh slate in regular courses.", lambda r: roof_tiles(r, (0.28, 0.33, 0.38), 7, 11, False)),
        ("Site_MillbrookDrill_Floor", "Site_MillbrookDrill_Floor", (4, 4), "Brick-red sports PVC without court lines.", lambda r: sports_floor(r, (0.85, 0.42, 0.36))),
        ("Site_KingsmeadArena_Facade", "Site_KingsmeadArena_Facade", (3, 3), "Pale blue-white metal cladding in 1 m horizontal courses.", lambda r: panels(r, (0.76, 0.85, 0.95), 1, 3, 0.087)),
        ("Site_KingsmeadArena_Roof", "Site_KingsmeadArena_Roof", (4, 4), "Light single-ply membrane with pale rooflight strips.", arena_membrane),
        ("Site_KingsmeadArena_Floor", "Site_KingsmeadArena_Floor", (4, 4), "Green sports PU without court lines.", lambda r: sports_floor(r, (0.50, 0.78, 0.58))),
        ("Site_AshfordHall_Facade", "Site_AshfordHall_Facade", (3, 3), "Brown-red stretcher-bond brick with a concrete band at 3 m intervals.", ashford_hall_facade),
        ("Site_AshfordHall_Roof", "Site_AshfordHall_Roof", (4, 4), "Dark felt with lead-grey upstand seams.", ashford_felt),
        ("Site_AshfordHall_Floor", "Site_AshfordHall_Floor", (4, 4), "Terracotta sports PVC without court lines.", lambda r: sports_floor(r, (0.90, 0.55, 0.42))),
        ("Site_CentralTramShed_Facade", "Site_CentralTramShed_Facade", (3, 3), "Sooty buff brick with blue-brick piers and a stone basal course.", tram_facade),
        ("Site_CentralTramShed_Roof", "Site_CentralTramShed_Roof", (3, 3), "Slate with a lighter ridge strip centred on V=0.", tram_slate),
        ("Site_CentralTramShed_Floor", "Site_CentralTramShed_Floor", (4, 4), "Light concrete with two filled-in rail traces 1.435 m apart.", lambda r: tram_floor(r, 4)),
        ("Site_WillowGreen_FacadePlinth", "Site_WillowGreen_FacadePlinth", (2, 2), "Cream render with a 0.354 m stone plinth and no timber panels.", lambda r: willow_facade(r, plinth_only=True)),
    ]


def build_set(entries, seed, output, sheet_path, columns=5, size_separator="×"):
    manifest = {}
    tile_px, gap, title = 144, 16, 40
    panel = tile_px * 3
    rows = (len(entries) + columns - 1) // columns
    sheet = Image.new("RGB", (columns * (panel + gap) + gap, rows * (panel + gap + title) + gap), "#262b31")
    draw = ImageDraw.Draw(sheet)
    for index, (stem, material, metres, description, make) in enumerate(entries):
        name = f"T_{stem}"
        rgb = make(np.random.default_rng(seed + index))
        values = np.clip(np.round(rgb * 255), 0, 255).astype(np.uint8)
        # Match endpoint texels as in ART-005. Pattern equations and noise also wrap.
        values[-1] = values[0]
        values[:, -1] = values[:, 0]
        image = Image.fromarray(values)
        path = output / f"{name}.png"
        image.save(path)
        manifest[name] = dict(file=path.name, pixels=[SIZE, SIZE], tile_metres=list(metres),
                              unity_texture_scale=[1 / m for m in metres], material=material,
                              colour_space="sRGB", channels="RGB", description=description,
                              edge_difference_max=0, file_bytes=path.stat().st_size)
        if stem == "Site_WillowGreen_Facade":
            manifest[name]["placement"] = ("Use the decorative tile on the bottom 2 m strip. "
                                           "Upper render and optional placement are explained in the handoff Result.")
        if stem == "Site_WillowGreen_FacadePlinth":
            manifest[name]["placement"] = "Register V=0 at ground level and use the tile on the bottom 2 m only."
        x = gap + index % columns * (panel + gap)
        y = gap + index // columns * (panel + gap + title)
        draw.text((x, y + 8), f"{name}   |   {metres[0]} {size_separator} {metres[1]} m", fill="#edf0f3", font_size=16)
        tile = image.resize((tile_px, tile_px), Image.Resampling.LANCZOS)
        for row in range(3):
            for col in range(3):
                sheet.paste(tile, (x + col * tile_px, y + title + row * tile_px))
    sheet.save(sheet_path)
    return manifest


def run(art008_only):
    output = BASE / "textures"
    review = BASE / "review"
    output.mkdir(exist_ok=True)
    review.mkdir(exist_ok=True)
    manifest_path = output / "texture_manifest.json"
    if art008_only:
        manifest = json.loads(manifest_path.read_text())
    else:
        manifest = build_set(specs(), 6006, output, review / "textures_tiled_3x3.png")
    manifest.update(build_set(art008_specs(), 8008, output, review / "textures_art008_3x3.png",
                              columns=4, size_separator="x"))
    manifest_path.write_text(json.dumps(manifest, indent=2) + "\n")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--art008", action="store_true", help="Rebuild ART-008 while preserving existing ART-006 files.")
    run(parser.parse_args().art008)
