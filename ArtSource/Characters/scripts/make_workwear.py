"""Procedural maintenance uniforms and hip pouch for the CHAR-003 atlas builder."""
import bmesh
import bpy
import numpy as np
from mathutils import Vector

ACCESSORY_RECT = (768, 384, 256, 128)


def enabled(settings):
    return settings.get("outfit", {}).get("type") == "work"


def measure(suit, rig, settings):
    trousers = {i for face in suit.data.polygons if face.material_index == 0
                for i in face.vertices}
    z = [suit.data.vertices[i].co.z for i in trousers]
    knee = rig.data.bones["calf_r"].head_local.copy()
    settings["_work_dimensions"] = (min(z), max(z), knee)
    top_z = min(suit.data.vertices[i].co.z for face in suit.data.polygons
                if face.material_index == 1 for i in face.vertices)
    settings["_work_top_hem"] = top_z


def alter_vertex(vertex, settings):
    """Add ease in the seat and knee and leave room for the boot shaft."""
    z = vertex.co.z
    _, waist, _ = settings["_work_dimensions"]
    ease = .009 + .006 * np.exp(-((z - .27 * settings["_height"]) / .16)**2)
    overlap = np.clip((z - (waist-.118))/.118, 0, 1)
    ease -= .027 * overlap
    if z < .19:
        ease += .007
    vertex.co += vertex.normal * ease


def shape_boots(obj):
    for vertex in obj.data.vertices:
        x, y, z = vertex.co
        vertex.co.x = x + np.sign(x) * 0.006 * np.clip((abs(x) - .07) / .14, -1, 1)
        if z < .115:
            vertex.co.y = y - .010 * np.clip((-y - .065) / .14, 0, 1)
        if z > .075:
            vertex.co.z = .075 + (z - .075) * .88
    obj.data.update()


def shape_hair(obj, rig):
    """Sweep the lower bob cards behind the ear into the low bun."""
    head = rig.data.bones["head"].head_local
    for v in obj.data.vertices:
        x, y, z = v.co
        tuck = float(np.clip((head.z + .083 - z) / .105, 0, 1))
        tuck *= .72 + .28 * float(np.clip((y - head.y) / .06, 0, 1))
        gather = Vector((x * .26, head.y + .078, head.z + .004))
        v.co = v.co.lerp(gather, tuck)
    obj.data.update()


def rounded_box(x, y, w, h, r):
    dx, dy = np.abs(x) - w + r, np.abs(y) - h + r
    return np.hypot(np.maximum(dx, 0), np.maximum(dy, 0)) + np.minimum(np.maximum(dx, dy), 0) - r


def paint(settings, pos, upper, shoes):
    """Colour garment samples in body space so detailing continues across UV seams."""
    x, y, z = np.moveaxis(pos, -1, 0)
    ax = abs(x)
    height = settings["_height"]
    hem, waist, knee = settings["_work_dimensions"]
    rgb = np.empty((*x.shape, 3))
    if shoes:
        rgb[:] = [54, 53, 50]
        rgb[z < .042] = [32, 34, 36]
        rgb[(z > .034) & (z < .042)] = [79, 74, 65]
        rgb[(z < .020) & (np.sin(y * 245) > .27)] = [46, 47, 45]
        rgb[(y < -.139) & (z > .042)] = [42, 44, 44]
        rgb[(abs(y + .139) < .003) & (z > .042)] = [80, 77, 70]
        laces = (z > .074) & (abs(ax - .125) < .025) & (y < -.055) & (y > -.142)
        rgb[laces & (np.cos((y + z*.8)*340) > .58)] = [104, 100, 87]
        return rgb
    if not upper:
        cloth = np.array(settings["outfit"]["bottom_color"], dtype=float)
        rgb[:] = cloth
        rgb[z < hem + .033] = cloth * .72
        rgb[abs(z - hem - .036) < .002] = cloth * 1.22
        rgb[z > waist - .043] = cloth * .62
        front = y < knee.y - .024
        pad = rounded_box(ax - abs(knee.x), z - knee.z + .004, .061, .082, .021)
        rgb[(pad < 0) & front] = [34, 40, 48]
        rgb[(pad > -.005) & (pad < -.002) & front] = [87, 94, 103]
        ribs = np.minimum(abs(z - knee.z - .028), abs(z - knee.z + .026))
        rgb[(pad < -.012) & front & (ribs < .002)] = [51, 58, 65]
        side = ax > .125 + (.016 if settings["name"] == "Staff_A" else 0)
        pocket = rounded_box(y + .036, z - (waist - .198), .063, .074, .008)
        rgb[side & (pocket < 0)] = cloth * .81
        rgb[side & (pocket < 0) & (pocket > -.005)] = cloth * 1.28
        flap = side & (pocket < -.002) & (z > waist - .16)
        rgb[flap] = cloth * 1.18
        rgb[flap & (abs(y + .036) < .007) & (abs(z - waist + .144) < .005)] = [33, 35, 38]
        return rgb
    rgb[:] = [178, 179, 176]
    front = y < -.042
    for center in (settings["_work_top_hem"] + .043, settings["_work_top_hem"] + .103):
        d = abs(z - center)
        rgb[(d < .024) & (ax < .208)] = [250, 249, 242]
        rgb[(d > .021) & (d < .025) & (ax < .208)] = [124, 128, 125]
    neck = settings["_neck_z"]
    polo = settings["outfit"]["top"] == "polo"
    placket = (ax < (.011 if polo else .009)) & front & (z > (neck - .165 if polo else height*.585))
    rgb[placket] = [81, 85, 88]
    collar = (z > neck - .051 + .37 * ax) & (ax < .123)
    leaves = front & (ax > .022) & (ax < .091) & (z > neck - .102 + .7 * abs(ax - .047))
    rgb[collar | leaves] = [79, 84, 88]
    rgb[(ax > .235) & (z < height*.732)] = [100, 103, 105]
    buttons = (neck - .071, neck - .127) if polo else np.arange(height*.59, neck-.055, .052)
    for button in buttons:
        rgb[front & (x*x + (z-button)**2 < .0034**2)] = [229, 224, 211]
    if not polo:
        pocket = rounded_box(x + .104, z - height*.735, .046, .037, .006)
        rgb[front & (pocket < 0)] = [150, 152, 150]
        rgb[front & (pocket < 0) & ((pocket > -.003) | (z > height*.744))] = [111, 116, 116]
    return rgb


def accessory(suit, rig, collection, settings, material):
    """Build the pouch from rounded-box sections and bind the entire pouch to the pelvis."""
    from build_character import activate

    _, waist, _ = settings["_work_dimensions"]
    hip = rig.data.bones["thigh_r"].head_local.x
    vertices = [v.co for v in suit.data.vertices if waist-.15 < v.co.z < waist-.08
                and v.co.x < hip and abs(v.co.y) < .105]
    x = min(v.x for v in vertices)
    bm = bmesh.new()
    region = bm.faces.layers.int.new("accessory_uv_region")
    deform = bm.verts.layers.deform.new()
    anchors = []

    def box(center, dimensions, bevel, tile):
        previous = set(bm.faces)
        result = bmesh.ops.create_cube(bm, size=1)
        verts = result["verts"]
        for v in verts:
            v.co = Vector(center) + Vector(tuple(c * size for c, size in zip(v.co, dimensions)))
        edges = {e for v in verts for e in v.link_edges}
        bmesh.ops.bevel(bm, geom=[*edges, *verts], offset=bevel, segments=1,
                        affect="EDGES")
        for f in set(bm.faces) - previous:
            f[region] = tile
        anchors.append((tile, center, dimensions))

    box((x+.005, .045, waist-.043), (.040, .072, .077), .006, 1)
    box((x-.017, .046, waist-.123), (.074, .128, .148), .013, 2)
    box((x-.041, .030, waist-.072), (.055, .133, .054), .008, 3)
    box((x-.058, .042, waist-.096), (.017, .035, .036), .004, 4)
    if settings["outfit"].get("tied_hair"):
        head = rig.data.bones["head"].head_local
        bun = bmesh.ops.create_uvsphere(bm, u_segments=16, v_segments=9, radius=1)["verts"]
        for v in bun:
            v.co = Vector((v.co.x*.054, head.y+.099+v.co.y*.050, head.z+.026+v.co.z*.049))
            for f in v.link_faces:
                f[region] = 5
        anchors.append((5, (0, head.y+.099, head.z+.026), (.108, .1, .098)))

    mesh = bpy.data.meshes.new("Work accessories")
    obj = bpy.data.objects.new(mesh.name, mesh)
    collection.objects.link(obj)
    obj.parent = rig
    obj.matrix_parent_inverse = suit.matrix_parent_inverse
    obj.matrix_basis = suit.matrix_basis
    hips = obj.vertex_groups.new(name="pelvis")
    head_group = obj.vertex_groups.new(name="head")
    by_tile = {tile: values for tile, *values in anchors}
    uv = bm.loops.layers.uv.new("Original")
    bm.normal_update()
    for f in bm.faces:
        tile = f[region]
        center, dimensions = by_tile[tile]
        axis = max(range(3), key=lambda i: abs(f.normal[i]))
        u, v = [(1, 2), (0, 2), (1, 0)][axis]
        for loop in f.loops:
            vertex = loop.vert
            vertex[deform][head_group.index if tile == 5 else hips.index] = 1
            q = .5 + (vertex.co[u] - center[u]) / dimensions[u]
            t = .5 + (vertex.co[v] - center[v]) / dimensions[v]
            loop[uv].uv = ((tile-1 + .05 + q*.90)/5, .04 + t*.92)
        f.smooth = tile == 5
    bmesh.ops.triangulate(bm, faces=list(bm.faces))
    pouch_triangles = sum(f[region] != 5 for f in bm.faces)
    assert pouch_triangles <= 300
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(material)
    atlas = mesh.uv_layers.new(name="Atlas")
    original = mesh.uv_layers["Original"]
    x, y, w, h = ACCESSORY_RECT
    for i, sample in enumerate(original.data):
        u, v = sample.uv
        atlas.data[i].uv = ((x+4+u*(w-8))/1024, (y+4+v*(h-8))/1024)
    mesh.uv_layers.active = atlas
    atlas.active_render = True
    activate(obj)
    return obj, pouch_triangles


def accessory_texture(path, write_png, settings):
    n = 128
    y, x = np.mgrid[:n, :n]
    grain = np.sin(x * 1.31) * np.sin(y * 1.47) * 2
    colors = ([63, 66, 65], [47, 50, 50], [71, 74, 69], [51, 54, 51],
              settings["scalp_root_rgb"])
    atlas = np.full((n, 5*n, 4), 255, dtype=np.uint8)
    for tile, color in enumerate(colors):
        rgb = np.array(color)[None, None, :] + grain[:, :, None]
        if tile in (1, 2):
            stitch = ((x == 10) | (x == n-11) | (y == n-12)) & ((x+y)%5 < 3)
            rgb[stitch] += 37
        if tile == 3:
            rgb[39:89, 39:89] += 35
            rgb[48:79, 48:79] -= 47
        if tile == 4:
            strand = np.sin(x*.52 + .003*(y-62)**2) + np.sin(x*1.35 + y*.13)
            rgb += strand[:, :, None]*3
        atlas[:, tile*n:(tile+1)*n, :3] = np.uint8(rgb.clip(0, 255))
    write_png(path, atlas)


def remove_covered_lower_body(body, settings):
    """Remove hidden legs and feet so deep kneeling cannot expose skin through the workwear."""
    _, waist, _ = settings["_work_dimensions"]
    bm = bmesh.new()
    bm.from_mesh(body.data)
    removed = [f for f in bm.faces if max(v.co.z for v in f.verts) < waist - .035]
    count = len(removed)
    bmesh.ops.delete(bm, geom=removed, context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.to_mesh(body.data)
    bm.free()
    return count
