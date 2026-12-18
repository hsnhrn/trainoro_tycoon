"""CHAR-008 uniforms built through the existing MPFB/atlas pipeline."""
import argparse
import json
import os
import traceback
from pathlib import Path
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import build_character as builder
import make_sportswear
import make_workwear as work
import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

ROOT = Path(__file__).resolve().parents[1]
JOBS = ("Reception", "Cleaner", "Cafe", "Physio")
COLORS = dict(zip(JOBS, ((20, 150, 160), (70, 160, 60), (150, 40, 60), (110, 170, 230))))


def paint(settings, pos, upper, shoes):
    x, y, z = np.moveaxis(pos, -1, 0)
    opt = settings["outfit"]
    job = opt["job"]
    rgb = np.empty((*x.shape, 3))
    if shoes:
        rgb[:] = [227, 231, 236] if job == "Physio" else [43, 45, 48]
        rgb[z < .042] = [166, 177, 191] if job == "Physio" else [29, 32, 34]
        lace = (abs(abs(x)-.105) < .027) & (y < -.048) & (y > -.155) & (z > .059)
        rgb[lace & (np.cos((y + z*.8)*320) > .58)] = [247, 248, 249] if job == "Physio" else [75, 76, 80]
        return rgb
    ax = abs(x)
    front = y < -.035
    if not upper:
        color = np.array(opt["bottom_color"])
        rgb[:] = color
        hem, waist, _ = settings["_work_dimensions"]
        rgb[z < hem + .024] = color*.83
        rgb[z > waist - .036] = color*.83
        rgb[front & (abs(ax-.097) < .003)] = color*1.12
        if job == "Cleaner":
            pocket = work.rounded_box(y+.024, z-waist+.185, .052, .059, .008)
            rgb[(ax > .124) & (pocket < 0)] = color*.87
            rgb[(ax > .124) & (pocket > -.005) & (pocket < 0)] = color*1.22
        return rgb
    neck = settings["_neck_z"]
    polo = opt["top"] == "polo"
    rgb[:] = [231, 232, 230] if job != "Cleaner" else [207, 212, 208]
    collar = (z > neck-.054+.38*ax) & (ax < .125)
    rgb[collar] *= .86
    placket = (ax < .011) & front & (z > (neck-.17 if polo else settings["_work_top_hem"]))
    rgb[placket] *= .85
    for button in np.arange(neck-.073, neck-(.17 if polo else .43), -.053):
        rgb[front & (x*x+(z-button)**2 < .0036**2)] = [179, 187, 184]
    if job in ("Cleaner", "Physio"):
        pocket = work.rounded_box(x-.092, z-neck+.172, .038, .044, .005)
        rgb[front & (pocket < 0)] *= .92
        rgb[front & (pocket < 0) & (pocket > -.004)] *= .83
    if job == "Cleaner":
        rgb[(z < settings["_work_top_hem"]+.018)] *= .84
    return rgb


def apron(suit, settings, bm, tile):
    """Cut an apron pattern over the fitted uniform, using the waist as its anchor."""
    mesh = suit.data
    surface = BVHTree.FromPolygons([v.co.copy() for v in mesh.vertices],
                                   [tuple(f.vertices) for f in mesh.polygons], all_triangles=True)
    _, waist, _ = settings["_work_dimensions"]
    knee = settings["_work_dimensions"][2].z
    top = settings["_neck_z"]-.145
    pattern = [(top,.107), (top-.09,.123), (waist,.20), (waist-.075,.205),
               (waist-.16,.201), (waist-.26,.195), (knee+.045,.181)]
    rows = []
    for z, width in pattern:
        row = []
        for i in range(13):
            u = (i-6)/6
            x = u*width
            hit = surface.ray_cast(Vector((x,-.55,z)), Vector((0,1,0)))[0]
            y = min(hit.y-.016, -.087+.030*abs(u)**3) if hit else -.098+.03*abs(u)**3
            y -= .012 + .037*np.exp(-((z-waist+.05)/.116)**2)
            if z < waist-.035:
                y -= .024*(1-abs(u)) + .005*np.cos(u*11)
            row.append(bm.verts.new((x,y,z)))
        rows.append(row)
    for j in range(len(rows)-1):
        for i in range(12):
            bm.faces.new((rows[j][i], rows[j+1][i], rows[j+1][i+1], rows[j][i+1]))[tile] = 1

    # Neck straps seat against the shirt at each cross section.
    for sign in (-1, 1):
        strip = []
        for x,z in [(sign*.093,top-.012),(sign*.081,top+.07),
                    (sign*.064,settings["_neck_z"]-.02),(sign*.054,settings["_neck_z"]+.005)]:
            edge = []
            for side in (-1,1):
                xx = x+side*.009
                hit = surface.ray_cast(Vector((xx,-.45,z)),Vector((0,1,0)))[0]
                edge.append(bm.verts.new((xx,hit.y-.010 if hit else -.072,z)))
            strip.append(edge)
        for a,b in zip(strip,strip[1:]):
            bm.faces.new((a[1],b[1],b[0],a[0]))[tile] = 2


def accessories(suit, rig, collection, settings, material):
    bm = bmesh.new()
    region = bm.faces.layers.int.new("tile")
    if settings["outfit"]["job"] == "Cafe":
        apron(suit, settings, bm, region)
    if settings["outfit"].get("tied_hair"):
        p = rig.data.bones["head"].head_local
        for v in bmesh.ops.create_uvsphere(bm, u_segments=14, v_segments=8, radius=1)["verts"]:
            v.co = Vector((v.co.x*.048, p.y+.096+v.co.y*.040, p.z+.028+v.co.z*.044))
            for f in v.link_faces:
                f[region] = 3
    uv = bm.loops.layers.uv.new("Original")
    bm.normal_update()
    for face in bm.faces:
        tile = face[region]
        face.smooth = True
        axis = max(range(3), key=lambda i: abs(face.normal[i]))
        for loop in face.loops:
            x,y,z = loop.vert.co
            u = np.clip(x/.43+.5,.03,.97)
            v = np.clip((z-settings["_work_dimensions"][2].z-.04)/.77,.03,.97)
            if tile == 2:
                v = np.clip((z-settings["_neck_z"]+.17)/.19,.03,.97)
            if tile == 3:
                p = rig.data.bones["head"].head_local
                centered = (x, y-p.y-.096, z-p.z-.028)
                a,b = [(1,2),(0,2),(0,1)][axis]
                u,v = .5+centered[a]*9,.5+centered[b]*9
            loop[uv].uv = ((tile-1+u)/3,v)
    bmesh.ops.triangulate(bm, faces=list(bm.faces))
    mesh = bpy.data.meshes.new("Uniform details")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(mesh.name, mesh)
    collection.objects.link(obj)
    obj.parent = rig
    obj.matrix_parent_inverse = suit.matrix_parent_inverse
    obj.matrix_basis = suit.matrix_basis
    mesh.materials.append(material)
    if settings["outfit"]["job"] == "Cafe":
        make_sportswear.transfer_weights(obj, settings["_body_weight_source"])
    elif len(mesh.vertices):
        obj.vertex_groups.new(name="head").add(list(range(len(mesh.vertices))), 1, "REPLACE")
    original = mesh.uv_layers["Original"]
    atlas = mesh.uv_layers.new(name="Atlas")
    for a,b in zip(atlas.data,original.data):
        u,v = b.uv
        a.uv = ((772+u*248)/1024,(388+v*120)/1024)
    mesh.uv_layers.active = atlas
    atlas.active_render = True
    return obj, 0


def accessory_texture(path, write, settings):
    y,x = np.mgrid[:256,:256]
    grain = np.sin(x*.88+y*.29)*np.cos(y*.96-x*.15)*2
    image = np.full((256,768,4), 255, dtype=np.uint8)
    fabric = np.array([43,50,53]) + grain[:,:,None]
    stitch = ((y > 229)&(y < 232)) & (x%5 < 3)
    fabric[stitch] += 10
    pocket = (abs(x-139)<49)&(y>110)&(y<162)
    fabric[pocket] += 5
    fabric[pocket & ((abs(x-139)>45)|(y>158)|(y<114))] += 11
    image[:,:256,:3] = fabric
    image[:,256:512,:3] = np.array([43,50,53]) + grain[:,:,None]
    image[:,512:,:3] = np.array(settings["scalp_root_rgb"]) + (grain+2*np.sin(x*.4+.006*(y-115)**2))[:,:,None]
    write(path,image)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--job", choices=JOBS, required=True)
    job = parser.parse_args(sys.argv[sys.argv.index("--")+1:]).job
    name = "Staff_"+job
    work.paint = paint
    work.accessory = accessories
    work.accessory_texture = accessory_texture
    # MPFB startup falls back to the portable folder when its preferences are unavailable.
    import addon_utils
    enable = addon_utils.enable

    def enable_local(module, **kwargs):
        if module == "bl_ext.user_default.mpfb":
            plugin = bpy.context.preferences.addons.get(module)
            if plugin:
                plugin.preferences.mpfb_user_data = str(ROOT/"work/char008/mpfb")
        return enable(module, **kwargs)

    addon_utils.enable = enable_local
    result = builder.run(ROOT/"specs"/(name+".json"), ROOT/(name+".blend"), ROOT/"export"/name)
    print(json.dumps(result), flush=True)


if __name__ == "__main__":
    try:
        main()
    except Exception:
        traceback.print_exc()
        sys.stdout.flush()
        sys.stderr.flush()
        os._exit(1)
    sys.stderr.flush()
    os._exit(0)
