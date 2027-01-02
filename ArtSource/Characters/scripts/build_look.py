"""CHAR-011: a new head on a finished body. Reshapes only the head of <base>.blend, swaps hair, brows and the skin / hair parts of
the atlas; every vertex below the neck, all clothes, UVs and weights stay as they are.
blender -b --python-exit-code 1 -P build_look.py -- specs/looks/Look_M1.json"""
import json, sys
from pathlib import Path
import addon_utils, bpy, bmesh, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform
ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "scripts"))
from build_character import ASSETS, RECTS, activate
import OpenImageIO as oiio
def write_png(path, pixels):
    """Like build_character's, but the colours of see-through pixels are kept (the other one brightens them: pale hair edges)."""
    spec = oiio.ImageSpec(pixels.shape[1], pixels.shape[0], pixels.shape[2], oiio.UINT8); spec.attribute("oiio:UnassociatedAlpha", 1)
    f = oiio.ImageOutput.create(str(path)); f.open(str(path), spec)
    if not f.write_image(np.ascontiguousarray(pixels)): raise RuntimeError(f.geterror())
    f.close()
look = json.loads((ROOT / sys.argv[sys.argv.index("--") + 1]).read_text())
base = json.loads((ROOT / "specs" / (look["base"] + ".json")).read_text())
NAME, BASE = look["name"], look["base"]

bpy.ops.wm.open_mainfile(filepath=str(ROOT / (BASE + ".blend")))
runtime = ROOT / "work/mpfb"; runtime.mkdir(parents=True, exist_ok=True)
addon_utils.enable("bl_ext.user_default.mpfb", default_set=False)
prefs = bpy.context.preferences.addons.get("bl_ext.user_default.mpfb")
if prefs: prefs.preferences.mpfb_user_data = str(runtime)
from bl_ext.user_default.mpfb.services.humanservice import HumanService
from bl_ext.user_default.mpfb.services.targetservice import TargetService


def human(macro, targets, hair, brows):
    info = TargetService.get_default_macro_info_dict(); info.update(macro)
    body = HumanService.create_human(macro_detail_dict=info, feet_on_ground=True, scale=.1)
    for name, value in targets.items():
        sides = [name] if TargetService.target_full_path(name) else ["l-" + name, "r-" + name]
        for side in sides:
            path = TargetService.target_full_path(side)
            if not path: raise ValueError("no such target: " + side)
            TargetService.load_target(body, path, weight=value, name=side)
    HumanService.add_builtin_rig(body, "game_engine", import_weights=True)
    parts = {"skin": body}
    for part, asset in (("eyes", "low-poly"), ("hair", hair), ("eyebrows", brows)):
        if asset: parts[part] = HumanService.add_mhclo_asset(str(ASSETS / part / asset / (asset + ".mhclo")), body, asset_type=part.capitalize(), subdiv_levels=0, material_type="MAKESKIN")
    bpy.context.view_layer.update()
    return parts


def coords(obj):
    """World places with all shape keys, without modifiers."""
    if obj.data.shape_keys:
        keys = obj.data.shape_keys.key_blocks; ref = np.empty(len(obj.data.vertices) * 3, "f"); keys[0].data.foreach_get("co", ref); out = ref.copy()
        for k in keys[1:]:
            if k.value and not k.mute:
                c = np.empty_like(ref); k.data.foreach_get("co", c); out += (c - ref) * k.value
    else:
        out = np.empty(len(obj.data.vertices) * 3, "f"); obj.data.vertices.foreach_get("co", out)
    m = np.array(obj.matrix_world); return out.reshape(-1, 3) @ m[:3, :3].T + m[:3, 3]


old = human(base["macro"], {}, None, None)
macro = dict(base["macro"], race=look["race"]); macro["age"] = look.get("age", macro["age"])
new = human(macro, look.get("targets", {}), look.get("hair"), look["eyebrows"])
B, T = coords(old["skin"]), coords(new["skin"])
skin = old["skin"]
def group(name): 
    g = skin.vertex_groups.get(name); w = np.zeros(len(B))
    if g:
        for v in skin.data.vertices:
            for e in v.groups:
                if e.group == g.index: w[v.index] = e.weight
    return w
head, scalp, bodygroup = group("head"), group("scalp"), group("body") > .5
rim = bodygroup & (head > .3) & (head < .7)
shift = (T - B)[rim].mean(0)          # the neck's end stays where it was
T = T - shift
neck_z = bpy.data.objects[BASE].data.bones["neck_01"].head_local.z
up = np.clip((B[:, 2] - neck_z) / .03, 0, 1)     # nothing under the collar
D = (T - B) * (head * head * (3 - 2 * head) * up)[:, None]
print("LOOK neck shift", shift.round(4), "largest head move", np.abs(D[bodygroup]).max(0).round(4))

PART = "_Body" if BASE + "_Body" in bpy.data.objects else "_Mesh"   # coaches: clothes and body are one mesh
mesh_obj = bpy.data.objects[BASE + PART]; me = mesh_obj.data
before = np.array([v.co[:] for v in me.vertices]); uv = me.uv_layers[0]
def part_of(p):
    x, y = np.mean([uv.data[i].uv[:] for i in p.loop_indices], axis=0) * 1024
    return "hair" if x < 512 and y < 512 else "skin" if x < 512 else "eyebrows" if x >= 896 and 256 <= y < 384 else "eyes" if x >= 768 and 256 <= y < 384 else "other"
kind = [part_of(p) for p in me.polygons]
verts = {}
for p, k in zip(me.polygons, kind): verts.setdefault(k, set()).update(p.vertices)

skin.data.calc_loop_triangles()
tris = [tuple(t.vertices) for t in skin.data.loop_triangles if all(bodygroup[i] for i in t.vertices)]
tree = BVHTree.FromPolygons([Vector(c) for c in B], tris, all_triangles=True)
far = 0
for i in verts["skin"]:
    if before[i][2] < neck_z - .03: continue
    at, _, t, dist = tree.find_nearest(Vector(before[i])); far = max(far, dist)
    a, b, c = tris[t]
    me.vertices[i].co += barycentric_transform(at, Vector(B[a]), Vector(B[b]), Vector(B[c]), Vector(D[a]), Vector(D[b]), Vector(D[c]))
print("LOOK finished skin to source skin, at most (m)", round(far, 4))
eb, et = coords(old["eyes"]), coords(new["eyes"]) - shift
for i in verts["eyes"]:
    n = np.argmin(((eb - before[i]) ** 2).sum(1)); me.vertices[i].co += Vector(et[n] - eb[n])
me.update()

# Hair and brows: out with the old, in with the new.
bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
bmesh.ops.delete(bm, geom=[bm.faces[i] for i, k in enumerate(kind) if k in ("hair", "eyebrows")], context="FACES")
bm.to_mesh(me); bm.free(); uv = me.uv_layers[0]   # the old one is gone with the old faces
faces = [tuple(p.vertices) for p in me.polygons]
surface = BVHTree.FromPolygons([v.co.copy() for v in me.vertices], [f for f, p in zip(faces, me.polygons) if PART == "_Body" or part_of(p) == "skin"])   # a collar lifted the hair at the nape
clothes = [BVHTree.FromPolygons([v.co.copy() for v in c.data.vertices], [tuple(p.vertices) for p in c.data.polygons]) for c in bpy.data.objects if c.name.startswith(BASE + "_Outfit_")]
if not clothes: clothes = [BVHTree.FromPolygons([v.co.copy() for v in me.vertices], [f for f, k in zip(faces, [part_of(p) for p in me.polygons]) if k == "other"])]
head_z = bpy.data.objects[BASE].data.bones["head"].head_local.z
if "tuck_skin_m" in look:   # skin bridging the hollows of the inner collar goes back behind the cloth just behind it
    kinds = [part_of(p) for p in me.polygons]; cloth = clothes[0]; gone = {}
    for step in range(12):
        co = [v.co.copy() for v in me.vertices]; flesh = BVHTree.FromPolygons(co, [f for f, k in zip(faces, kinds) if k == "skin"]); own = [f for f, k in zip(faces, kinds) if k == "skin"]; push = {}; seen = 0
        for turn in (-35, 0, 35):
            d = Vector((np.sin(np.radians(turn)), np.cos(np.radians(turn)), 0))
            for xi in range(-45, 46):
                for zi in range(70):
                    o = Vector((xi * .002, -.06, neck_z - .115 + zi * .002)) - d * .5; a = flesh.ray_cast(o, d); b = cloth.ray_cast(o, d)
                    if a[0] is None or b[0] is None or not 0 <= b[3] - a[3] < .009: continue
                    seen += 1
                    for i in own[a[2]]: push[i] = max(push.get(i, 0), b[3] - a[3] + look["tuck_skin_m"])
        if step == 0: first = seen
        for i, much in push.items():
            much = min(much * .6, .014 - gone.get(i, 0))
            if much > 0: me.vertices[i].co.y += much; gone[i] = gone.get(i, 0) + much
        if not push: break
    me.update(); print("LOOK skin over the collar, rays", first, "->", seen, "vertices", len(gone))
added = []
for part in ("hair", "eyebrows"):
    if part not in new: continue
    src = new[part]; places = coords(src) - shift
    o = bpy.data.objects.new(NAME + "_" + part, src.data.copy()); bpy.context.scene.collection.objects.link(o)
    activate(o)
    if o.data.shape_keys: bpy.ops.object.shape_key_remove(all=True)
    o.data.vertices.foreach_set("co", places.astype("f").ravel()); o.vertex_groups.clear()
    o.data.calc_loop_triangles(); budget = look.get("hair_budget", 1300) if part == "hair" else 200
    print("LOOK", part, "triangles in the source", len(o.data.loop_triangles))
    if len(o.data.loop_triangles) > budget:
        m = o.modifiers.new("d", "DECIMATE"); m.ratio = budget / len(o.data.loop_triangles); m.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier="d")
    o.modifiers.new("t", "TRIANGULATE"); bpy.ops.object.modifier_apply(modifier="t")
    if part == "hair" and look.get("fringe_clear_m") is not None:   # the fringe ends above the eyes, its sides may hang lower
        e = np.array([me.vertices[i].co[:] for i in verts["eyes"]]); low = e[:, 2].mean() + look["fringe_clear_m"]; front = e[:, 1].min()
        for v in o.data.vertices:
            limit = low - max(0, abs(v.co.x) - .046) * 5
            if v.co.y < front + .012 and v.co.z < limit: v.co.z = limit + (v.co.z - limit) * .12
    if part == "hair" and "hair_ends_m" in look:   # above the collar
        for v in o.data.vertices: v.co.z = max(v.co.z, neck_z + look["hair_ends_m"])
    gap = look.get("hair_clearance_m", .004) if part == "hair" else .0008
    for v in o.data.vertices:
        at, n, _, dist = surface.find_nearest(v.co); signed = (v.co - at).dot(n)
        if dist < .015 and signed < gap: v.co += n * min(.009, gap - signed)
        elif part == "hair" and "hair_most_m" in look:   # strands that stand off lie down, closest at the nape
            crown, nape = look["hair_most_m"]; top = nape + (crown - nape) * min(1, max(0, (v.co.z - neck_z - .06) / .1))
            if dist > top: v.co = at + (v.co - at) * (top / dist)
    if part == "hair" and look.get("hair_hangs"):
        # The hanging part moves back as a whole, height by height, until the thickest outfit is clear of it in rest and when the back bends.
        hang = [v for v in o.data.vertices if v.co.z < neck_z + .07 and v.co.y > look.get("hang_from_y", .0)]; zs = np.arange(min(v.co.z for v in hang), neck_z + .08, .01); need = np.zeros(len(zs))
        for k, z in enumerate(zs):
            inner = [v.co.y for v in hang if abs(v.co.z - z) < .012]
            if not inner: continue
            outer = [hit[0].y for c in clothes for x in (-.03, -.015, 0, .015, .03) for hit in [c.ray_cast(Vector((x, .6, z)), Vector((0, -1, 0)), .6)] if hit[0]]
            if outer: need[k] = max(0, max(outer) + look.get("hang_gap_m", .006) - np.percentile(inner, 10))
        wide = np.array([need[max(0, k - 2):k + 3].max() for k in range(len(need))]); smooth = np.convolve(np.pad(wide, 3, "edge"), np.ones(7) / 7, "valid")
        print("LOOK hair moved back, at most (m)", smooth.max().round(3))
        for v in hang: v.co.y += np.interp(v.co.z, zs, smooth) * min(1, max(0, (neck_z + .07 - v.co.z) / .05))
    layer = o.data.uv_layers.active; layer.name = "Atlas"; x, y, w, h = RECTS[part]
    for d in layer.data: d.uv = ((x + 4 + d.uv[0] * (w - 8)) / 1024, (y + 4 + d.uv[1] * (h - 8)) / 1024)
    for l in [l for l in o.data.uv_layers if l.name != "Atlas"]: o.data.uv_layers.remove(l)
    groups = {b: o.vertex_groups.new(name=b) for b in ("head", "neck_01", "spine_03")}
    for v in o.data.vertices:
        t = min(1, max(0, (head_z - v.co.z) / (head_z - neck_z))) if part == "hair" and look.get("hair_hangs") else 0   # a plait follows the back, not only the head
        d = min(1, max(0, (neck_z - v.co.z) / .06)) if t else 0
        for b, w in (("head", 1 - t), ("neck_01", t * (1 - d)), ("spine_03", t * d)):
            if w > 0: groups[b].add([v.index], w, "REPLACE")
    o.data.materials.clear(); o.data.materials.append(me.materials[0]); added.append(o)
    o.matrix_world = mesh_obj.matrix_world.copy()   # the finished body stands on its soles, a little above the source
activate(mesh_obj)
for o in added: o.select_set(True)
bpy.ops.object.join()

# The atlas: new skin with painted hair roots, new hair, new brows; eyes, shoes and the rest as before.
def picture(path, size):
    im = bpy.data.images.load(str(path)); im.alpha_mode = "CHANNEL_PACKED"; im.colorspace_settings.name = "Non-Color"; im.scale(*size)
    a = np.empty(size[0] * size[1] * 4, "f"); im.pixels.foreach_get(a); bpy.data.images.remove(im); return a.reshape(size[1], size[0], 4)   # from below
def diffuse(folder, name):
    d = ASSETS / folder / name; line = next(l for l in (d / (name + ".mhmat")).read_text().splitlines() if l.startswith("diffuseTexture ")); return d / line.split(None, 1)[1]
atlas = picture(ROOT / "export" / BASE / (BASE + "_Atlas.png"), (1024, 1024))
def put(part, img):
    x, y, w, h = RECTS[part]; atlas[y:y + h, x:x + w] = np.pad(img, ((4, 4), (4, 4), (0, 0)), "edge")
img = picture(diffuse("skins", look["skin"]), (504, 504)); img[:, :, 3] = 1
img[:, :, :3] = np.clip(img[:, :, :3] * look.get("skin_gain", [1, 1, 1]), 0, 1)
# Roots only where this hair covers the head, fading out over the hairline.
hair_obj = new.get("hair")
if hair_obj:
    hp = coords(hair_obj) - shift; cover = BVHTree.FromPolygons([Vector(c) for c in hp], [tuple(p.vertices) for p in hair_obj.data.polygons])
    edges = np.array([e.vertices[:] for e in skin.data.edges]); under = np.zeros(len(T)); mid = np.array([0, T[scalp > .5][:, 1].mean(), T[scalp > .5][:, 2].mean() - .03])
    for i in np.flatnonzero(scalp > .01):
        out_ = Vector(T[i] - mid).normalized(); under[i] = cover.ray_cast(Vector(T[i]) - out_ * .004, out_, .05)[0] is not None
    for _ in range(look.get("root_fade", 2)):
        total = np.zeros(len(T)); count = np.zeros(len(T))
        for a, b in (edges.T, edges.T[::-1]): np.add.at(total, a, under[b]); np.add.at(count, a, 1)
        under = np.minimum(under, total / np.maximum(count, 1))
    scalp = scalp * under
su = skin.data.uv_layers.active.data; yy, xx = np.mgrid[0:504, 0:504]
def spread(weight):
    """A weight per vertex as a picture over the skin."""
    out = np.zeros((504, 504))
    for t in skin.data.loop_triangles:
        w = weight[list(t.vertices)]
        if w.max() < .01: continue
        a, b, c = [np.array(su[i].uv[:]) * 503 for i in t.loops]; den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(den) < 1e-9: continue
        x0, y0 = np.floor(np.minimum(np.minimum(a, b), c)).astype(int).clip(0, 503); x1, y1 = np.ceil(np.maximum(np.maximum(a, b), c)).astype(int).clip(0, 503)
        s = np.s_[y0:y1 + 1, x0:x1 + 1]; u = ((b[1] - c[1]) * (xx[s] - c[0]) + (c[0] - b[0]) * (yy[s] - c[1])) / den; v = ((c[1] - a[1]) * (xx[s] - c[0]) + (a[0] - c[0]) * (yy[s] - c[1])) / den
        out[s] = np.maximum(out[s], np.clip(u * w[0] + v * w[1] + (1 - u - v) * w[2], 0, 1) * ((u >= -.02) & (v >= -.02) & (u + v <= 1.02)))
    return out
covered = np.zeros((504, 504), bool)
for t in skin.data.loop_triangles:
    if not all(bodygroup[i] for i in t.vertices): continue
    a, b, c = [np.array(su[i].uv[:]) * 503 for i in t.loops]; den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
    if abs(den) < 1e-9: continue
    x0, y0 = np.floor(np.minimum(np.minimum(a, b), c)).astype(int).clip(0, 503); x1, y1 = np.ceil(np.maximum(np.maximum(a, b), c)).astype(int).clip(0, 503)
    s = np.s_[y0:y1 + 1, x0:x1 + 1]; u = ((b[1] - c[1]) * (xx[s] - c[0]) + (c[0] - b[0]) * (yy[s] - c[1])) / den; v = ((c[1] - a[1]) * (xx[s] - c[0]) + (a[0] - c[0]) * (yy[s] - c[1])) / den
    covered[s] |= (u >= 0) & (v >= 0) & (u + v <= 1)
def around(a): return sum(np.roll(a, d, k) for k in (0, 1) for d in (1, -1))
def past_seams(img, pixels=10):
    """The finished colours go on beyond the edge of the skin's pieces, or the seam shows as a line on the head. The edge itself is a mix already."""
    known = covered & (around(covered * 1) == 4); out = img.copy()
    for _ in range(pixels):
        n = around(known * 1.); fill = ~known & (n > 0); out[fill] = (around(out * known[:, :, None]) / np.maximum(n, 1)[:, :, None])[fill]; known |= fill
    return out
def tone(at): return np.array([np.average(img[:, :, k], weights=at) for k in range(3)])
# Legs as light as the arms, a nose no redder than the forehead.
legs = spread(np.clip(sum(group(b + e) for b in ("thigh", "calf") for e in ("_l", "_r")), 0, 1) * bodygroup); arms = spread(np.clip(sum(group(b + e) for b in ("lowerarm", "upperarm") for e in ("_l", "_r")), 0, 1) * bodygroup)
shins = spread(np.clip(group('calf_l') + group('calf_r'), 0, 1) * bodygroup); gain = tone(arms) / tone(shins); print("LOOK legs to arms", gain.round(3)); img[:, :, :3] *= 1 + (gain - 1) * legs[:, :, None]
face = bodygroup & (head > .9); tip = T[face][np.argmin(T[face][:, 1])]; away = np.linalg.norm(T - tip, axis=1)
nose = spread(np.clip((.034 - away) / .016, 0, 1) * face); brow_skin = spread(((np.abs(T[:, 0] - tip[0]) < .03) & (T[:, 2] > tip[2] + .07) & (T[:, 2] < tip[2] + .1) & (T[:, 1] < tip[1] + .05)) * face * 1.)   # the forehead: cheeks are red themselves
gain = tone(brow_skin) / tone(nose); print("LOOK nose to forehead", gain.round(3)); img[:, :, :3] *= 1 + (gain - 1) * look.get("nose_even", .4) * nose[:, :, None]   # all of it makes the nose yellow
img = np.clip(img, 0, 1)
if "lip_gain" in look: img[:, :, :3] *= 1 + (np.array(look["lip_gain"]) - 1) * spread(group("lips"))[:, :, None]; img = np.clip(img, 0, 1)
# Painted on the face, by place on the head: freckles, stubble, beard, shaved hair.
rng = np.random.default_rng(look.get("seed", 7)); grain = rng.random((504, 504))
if look.get("freckles") or look.get("beard"):
    low = T.min(0); size = T.max(0) - low; P = np.stack([spread((T[:, k] - low[k]) / size[k]) * size[k] + low[k] for k in range(3)], -1)
    on = spread(face * 1.) > .6; lips = spread(group("lips")); L = T[group("lips") > .5].mean(0); ax = np.abs(P[:, :, 0])
    soft = lambda v, w: np.clip(v / w + .5, 0, 1)
    if look.get("freckles"):
        zone = on & (P[:, :, 1] < tip[1] + .06) & (P[:, :, 2] > tip[2] - .012) & (P[:, :, 2] < tip[2] + .03) & (lips < .05); ys, xs = np.nonzero(zone); dots = np.zeros((504, 504))
        for k in rng.choice(len(ys), min(len(ys), look["freckles"]["count"]), replace=False):
            r = rng.uniform(.1, .75); dots = np.maximum(dots, np.clip(r + .5 - np.hypot(yy - ys[k], xx - xs[k]), 0, 1) * rng.uniform(.4, 1))
        al = (dots * zone * look["freckles"]["strength"])[:, :, None]; img[:, :, :3] = img[:, :, :3] * (1 - al) + np.array(look["freckles"]["rgb"]) / 255 * al
    if look.get("beard"):
        back = P[:, :, 1] - L[1]; top = L[2] + np.where(ax < .03, .017, np.where(ax < .045, .017 - (ax - .03) * 1.6, -.007)) + np.clip(back - .035, 0, 1) * .95
        al = soft(top - P[:, :, 2], .010) * soft(P[:, :, 2] - (L[2] - .062), .02) * (1 - np.clip((lips - .75) * 4, 0, 1)) * (1 - np.clip(spread(group('ears')) * 3, 0, 1)) * on * soft(.105 - back, .015)
        al = (al * look["beard"]["strength"] * (1 - look["beard"].get("grain", .35) * grain))[:, :, None]; img[:, :, :3] = img[:, :, :3] * (1 - al) + np.array(look["beard"]["rgb"]) / 255 * al
if look.get("shaved"):
    al = spread(scalp)
    for _ in range(40): al = np.where(covered, (al + around(al * covered) / np.maximum(around(covered * 1.), 1)) / 2, 0)   # a soft hairline, only from skin to skin
    al = np.clip((al - .3) / .6, 0, 1) * look["shaved"]["strength"] * (1 - .3 * grain); al = al[:, :, None]; img[:, :, :3] = img[:, :, :3] * (1 - al) + np.array(look["shaved"]["rgb"]) / 255 * al
if not hair_obj: scalp = scalp * 0
root = np.array(look["scalp_root_rgb"]) / 255; al = np.clip((spread(scalp) - look.get("root_from", .35)) / .45, 0, 1)[:, :, None]
img[:, :, :3] = img[:, :, :3] * (1 - al) + root * al
put("skin", past_seams(img))
def dyed(img, rgb, contrast):
    """Another hair colour: the picture's light and dark kept, by contrast."""
    lum = img[:, :, :3] @ np.array([.3, .59, .11]); strong = img[:, :, 3] > .7
    if strong.any(): img[:, :, :3] = np.clip(np.array(rgb) / 255 * (np.maximum(lum, .01) / lum[strong].mean())[:, :, None] ** contrast, 0, 1)
    return img
if "hair" in new:
    img = picture(diffuse("hair", look["hair"]), (504, 504)); img[:, :, :3] = np.clip(img[:, :, :3] * look.get("hair_gain", [1, 1, 1]), 0, 1)
    if "hair_rgb" in look: img = dyed(img, look["hair_rgb"], look.get("hair_contrast", .8))
    img[:, :, 3] = np.clip(img[:, :, 3] * look.get("hair_solid", 1), 0, 1)
    put("hair", img)
img = picture(diffuse("eyebrows", look["eyebrows"]), (120, 120)); put("eyebrows", dyed(img, look["brow_rgb"], .5) if "brow_rgb" in look else img)
if "eye_colour" in look: img = picture(ASSETS / "eyes/materials" / (look["eye_colour"] + "_eye.png"), (120, 120)); img[:, :, 3] = 1; put("eyes", img)
# Only what the body uses (the source skin is a whole person with a printed web address), with a margin of 4 pixels.
def grow(mask):
    for _ in range(4):
        m = mask.copy(); m[1:] |= mask[:-1]; m[:-1] |= mask[1:]; m[:, 1:] |= mask[:, :-1]; m[:, :-1] |= mask[:, 1:]; mask = m
    return mask
used = np.zeros((1024, 1024), bool); me.calc_loop_triangles(); au = me.uv_layers["Atlas"].data; yy, xx = np.mgrid[0:1024, 0:1024]
for t in me.loop_triangles:
    a, b, c = [np.array(au[i].uv[:]) * 1024 for i in t.loops]
    if max(a[0], b[0], c[0]) > 513 or min(a[1], b[1], c[1]) < 511: continue
    den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
    if abs(den) < 1e-9: continue
    x0, y0 = np.floor(np.minimum(np.minimum(a, b), c)).astype(int).clip(0, 1023); x1, y1 = np.ceil(np.maximum(np.maximum(a, b), c)).astype(int).clip(0, 1023); s = np.s_[y0:y1 + 1, x0:x1 + 1]
    u = ((b[1] - c[1]) * (xx[s] + .5 - c[0]) + (c[0] - b[0]) * (yy[s] + .5 - c[1])) / den; v = ((c[1] - a[1]) * (xx[s] + .5 - c[0]) + (a[0] - c[0]) * (yy[s] + .5 - c[1])) / den
    used[s] |= (u >= -.05) & (v >= -.05) & (u + v <= 1.05)
used = grow(used); atlas[512:, :512][~used[512:, :512]] = 0   # see-through: Unity's import pads the edges there (KI-047)
# See-through pixels take the colour of the hair beside them, or the strands get pale edges.
for part in ("hair", "eyebrows"):
    x, y, w, h = RECTS[part]; im = atlas[y:y + h, x:x + w]; solid = im[:, :, 3] > .9
    if not solid.any(): continue
    rgb = np.where(solid[:, :, None], im[:, :, :3], 0); known = solid.copy()
    for _ in range(12):
        n = np.zeros(known.shape); add = np.zeros(rgb.shape)
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            k = np.roll(known, (dy, dx), (0, 1)); n += k; add += np.roll(rgb, (dy, dx), (0, 1)) * k[:, :, None]
        fill = ~known & (n > 0); rgb[fill] = add[fill] / n[fill][:, None]; known |= fill
    rgb[~known] = im[:, :, :3][solid].mean(0); im[:, :, :3] = rgb
out = ROOT / "export" / NAME; out.mkdir(parents=True, exist_ok=True)
write_png(out / (NAME + "_Atlas.png"), np.uint8(np.rint(np.clip(atlas, 0, 1) * 255))[::-1])

# Below the neck nothing may have moved.
after = {tuple(np.round(v.co, 6)) for v in me.vertices}; neck = neck_z
kept = [i for i in verts["skin"] | verts.get("other", set()) if before[i][2] < neck]
now = np.array([v.co[:] for v in me.vertices]); far_moved = max((np.sqrt(((now - before[i]) ** 2).sum(1)).min() for i in kept if tuple(np.round(Vector(before[i]), 6)) not in after), default=0)
moved = int(far_moved > (.016 if "tuck_skin_m" in look else 1e-4))
for o in list(bpy.data.objects):
    if not (o.name == BASE or o.name.startswith(BASE + "_")): bpy.data.objects.remove(o, do_unlink=True)
mat = me.materials[0]
for n in mat.node_tree.nodes:
    if n.type == "TEX_IMAGE": n.image = bpy.data.images.load(str(out / (NAME + "_Atlas.png")))
mat.name = NAME + "_Body"
for o in bpy.data.objects: o.name = o.name.replace(BASE, NAME, 1)
for o in bpy.data.objects: 
    if o.type == "MESH": o.data.name = o.name
for m in list(bpy.data.meshes) + list(bpy.data.images):
    if not m.users: (bpy.data.meshes if isinstance(m, bpy.types.Mesh) else bpy.data.images).remove(m)
weights = max(abs(sum(g.weight for g in v.groups) - 1) for v in me.vertices)
res = dict(name=NAME, base=BASE, triangles=sum(len(p.vertices) - 2 for p in me.polygons), vertices=len(me.vertices), checked_below_neck=len(kept), largest_move_below_neck_mm=round(float(far_moved) * 1000, 3), ok=not moved, uv_layers=[l.name for l in me.uv_layers], weight_sum_max_error=weights, max_weights=max(len(v.groups) for v in me.vertices), head_height_m=max(v.co.z for v in me.vertices))
(ROOT / "review/looks" / (NAME + "_build.json")).write_text(json.dumps(res, indent=1)); print("LOOK", json.dumps(res))
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT / (NAME + ".blend")), compress=True)
# For the game: the skeleton and the body only. The clothes are the base body's own.
bpy.ops.object.select_all(action="DESELECT")
for o in bpy.data.objects:
    if o.type == "ARMATURE" or o.name == NAME + PART: o.hide_set(False); o.hide_viewport = False; o.select_set(True); bpy.context.view_layer.objects.active = o
bpy.ops.export_scene.fbx(filepath=str(out / (NAME + ".fbx")), use_selection=True, object_types={"ARMATURE", "MESH"}, apply_scale_options="FBX_SCALE_ALL",
    bake_space_transform=False, axis_forward="-Z", axis_up="Y", add_leaf_bones=False, mesh_smooth_type="FACE", use_mesh_modifiers=True, bake_anim=False, path_mode="AUTO")
