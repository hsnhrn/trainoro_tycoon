"""Build and validate ART-015 using Blender 5.2.3.

Run blender -b -t 2 --python-exit-code 1 -P scripts/build_tournament_table.py.
Run the same script with -- --verify-fbx to check the saved FBX against the blend.
All Blender coordinates are in metres with +X along the length and Z up.
"""
from collections import Counter
import json
import os
from pathlib import Path
import sys
import traceback

import bmesh
import bpy
from mathutils import Vector
from mathutils.kdtree import KDTree

ROOT = Path(__file__).resolve().parents[1]
SKILLS = Path.home() / ".claude/plugins/cache/blender-agent-skills/blender-agent-skills/1.1.0/skills"
sys.dont_write_bytecode = True
sys.path.insert(0, str(ROOT.parent / "Equipment/scripts"))
from build_tables import TOP_Z, net_assembly, top_slab
from kit import Builder, MATS

sys.path.insert(0, str(SKILLS / "blender-asset-qa/scripts"))
sys.path.insert(0, str(SKILLS / "blender-export-pipelines/scripts"))
import export_asset
import qa_check

NAME = "Table_Tournament"
LENGTH, WIDTH = 2.74, 1.525
FRAME = "TableFrame"
FBX = ROOT / "export" / f"{NAME}.fbx"
BLEND = ROOT / "TournamentTable.blend"
REPORT = ROOT / "review/qa.json"


def loft(builder, material, rings):
    """Make a closed solid between equally sized convex sections."""
    bm = bmesh.new()
    sections = [[bm.verts.new(co) for co in ring] for ring in rings]
    caps = [bm.faces.new(section) for section in (sections[0], sections[-1])]
    for a, b in zip(sections, sections[1:]):
        for i in range(len(a)):
            j = (i + 1) % len(a)
            bm.faces.new((a[i], a[j], b[j], b[i]))
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bmesh.ops.triangulate(bm, faces=caps)
    builder.add_bm(material, bm)
    bm.free()


def chamfered_ring(z, cx, cy, dx, dy, cut, sx, sy):
    corners = [(-dx+cut, -dy), (dx-cut, -dy), (dx, -dy+cut), (dx, dy-cut),
               (dx-cut, dy), (-dx+cut, dy), (-dx, dy-cut), (-dx, -dy+cut)]
    return [(sx*(cx+x), sy*(cy+y), z) for x, y in corners]


def base(builder):
    # The apex of each blade carries the crossmember. The knee sweeps back
    # toward the net, then widens to meet the low, chamfered floor shoe.
    blade = [
        (.053, .402, .495, .157, .067, .016),
        (.149, .375, .478, .118, .061, .016),
        (.302, .465, .454, .108, .062, .016),
        (.555, .686, .464, .137, .076, .023),
        (.652, .838, .492, .171, .090, .028),
        (.712, .891, .504, .182, .095, .028),
    ]
    shoe = [
        (.011, .440, .502, .263, .119, .051),
        (.044, .440, .502, .266, .121, .051),
        (.066, .433, .502, .234, .104, .046),
    ]
    pad = [
        (0, .440, .502, .242, .101, .043),
        (.017, .440, .502, .246, .105, .046),
    ]
    for sx in (-1, 1):
        builder.box("Metal", (sx*.905, 0, .689), (.264, 1.401, .107))
        for sy in (-1, 1):
            for material, profile in ((FRAME, blade), ("Metal", shoe), ("Rubber", pad)):
                loft(builder, material, [chamfered_ring(*ring, sx, sy) for ring in profile])


def apron(builder):
    rail = [(-1.28, .741), (1.28, .741), (1.24, .687), (1.10, .639),
            (-1.10, .639), (-1.24, .687)]
    skirt = [(-1.232, .706), (1.232, .706), (1.212, .685), (1.087, .655),
             (-1.087, .655), (-1.212, .685)]
    for side in (-1, 1):
        loft(builder, "Metal", [[(x, side*y, z) for x, z in rail] for y in (.672, .720)])
        loft(builder, FRAME, [[(x, side*y, z) for x, z in skirt] for y in (.714, .727)])
        builder.box("Metal", (side*1.226, 0, .704), (.046, 1.358, .068))


def parts(root):
    return {ob.data.materials[0].name: ob for ob in root.children}


def points(objects):
    return [ob.matrix_world @ v.co for ob in objects for v in ob.data.vertices]


def vec(value):
    return [round(float(component), 6) for component in value]


def bounds(vertices):
    return [Vector([fn(v[i] for v in vertices) for i in range(3)]) for fn in (min, max)]


def faces(ob):
    # Canonicalize cyclic vertex order while retaining face winding.
    inventory = Counter()
    for poly in ob.data.polygons:
        ring = tuple(tuple(ob.data.vertices[i].co) for i in poly.vertices)
        start = ring.index(min(ring))
        inventory[ring[start:] + ring[:start]] += 1
    return inventory


def clear_objects():
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob, do_unlink=True)


def measure(root, reference, frame_parts):
    bpy.context.view_layer.update()
    actual = parts(root)
    stock = parts(reference)
    for material, ob in stock.items():
        expected_faces = faces(ob)
        actual_faces = faces(actual[material])
        assert expected_faces <= actual_faces, material
        if material != "Metal":
            assert expected_faces == actual_faces, material

    lo, hi = bounds(points(actual.values()))
    slab_lo, slab_hi = bounds(points([actual["TableTop"]]))
    net_lo, net_hi = bounds(points([actual["Net"]]))
    white_top = max(v.z for v in points([actual["White"]]))
    post = [v for v in points([stock["Metal"]]) if v.z > TOP_Z]
    post_lo, post_hi = bounds(post)
    frame_lo, frame_hi = bounds(points(frame_parts))
    pivot = vec(root.matrix_world.translation)
    names = sorted(actual)
    assert names == sorted(("TableTop", "White", "Metal", "Rubber", "Net", FRAME))
    assert all(ob.name == f"{NAME}_{material}" and len(ob.material_slots) == 1
               for material, ob in actual.items())
    assert pivot == [0, 0, 0] and root.type == "EMPTY"
    assert vec((slab_hi.x-slab_lo.x, slab_hi.y-slab_lo.y, slab_hi.z)) == [LENGTH, WIDTH, TOP_Z]
    assert lo.z == 0 and frame_lo.z == 0
    assert vec((net_hi.z-slab_hi.z, net_lo.z-slab_hi.z)) == [.1525, .002]
    assert vec((post_lo.y+.011, post_hi.y-.011)) == [-.915, .915]
    assert all(abs(v.x) <= LENGTH/2 and abs(v.y) <= WIDTH/2+.05 for v in (frame_lo, frame_hi))
    images = [node.name for ob in actual.values()
              for node in ob.data.materials[0].node_tree.nodes if node.type == "TEX_IMAGE"]
    assert not images

    qa = qa_check.run(objects=[ob.name for ob in actual.values()], profile="game", uv=False)
    stock_qa = qa_check.run(objects=[ob.name for ob in stock.values()], profile="game", uv=False)
    triangles = sum(stats["tris"] for stats in qa["objects"].values())
    assert triangles <= 1500
    print(json.dumps({key: qa[key] for key in ("pass", "errors", "warnings")}), flush=True)
    return {
        "blender_version": bpy.app.version_string,
        "coordinate_system": "Blender model space, metres, Z up",
        "root": NAME,
        "children": sorted(ob.name for ob in actual.values()),
        "triangles": triangles,
        "materials": names,
        "material_count": len(names),
        "textures": 0,
        "bounds_xyz_m": [vec(lo), vec(hi)],
        "dimensions_xyz_m": vec(hi-lo),
        "pivot_xyz_m": pivot,
        "long_axis_xyz": [1, 0, 0],
        "playing_surface_xy_m": vec((slab_hi-slab_lo)[:2]),
        "top_height_m": round(slab_hi.z, 6),
        "net_height_above_surface_m": round(net_hi.z-slab_hi.z, 6),
        "net_tape_top_above_surface_m": round(white_top-slab_hi.z, 6),
        "net_clearance_above_surface_m": round(net_lo.z-slab_hi.z, 6),
        "net_post_centres_y_m": vec((post_lo.y+.011, post_hi.y-.011)),
        "net_post_centre_overhang_per_side_m": round(post_hi.y-.011-slab_hi.y, 6),
        "undercarriage_bounds_xyz_m": [vec(frame_lo), vec(frame_hi)],
        "undercarriage_overhang_xyz_m": vec((max(0, frame_hi.x-slab_hi.x, slab_lo.x-frame_lo.x),
                                            max(0, frame_hi.y-slab_hi.y, slab_lo.y-frame_lo.y), 0)),
        "art002_geometry_match": {
            "method": "Exact vertex coordinates, polygon counts and winding against a fresh "
                      "stock top_slab/net_assembly build at competition dimensions",
            "matched_faces_per_material": {material: len(ob.data.polygons)
                                           for material, ob in stock.items()},
        },
        "qa_profile": "game",
        "uv_check": False,
        "uv_check_reason": "Flat materials with no textures. The shared helper supplies box UVs.",
        "blender_asset_qa": qa,
        "art002_assembly_qa_warnings": stock_qa["warnings"],
    }


def build():
    clear_objects()
    for mat in list(bpy.data.materials):
        bpy.data.materials.remove(mat)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1
    MATS[FRAME] = (.45, .03, .04, 1)

    stock = Builder()
    top_slab(stock, LENGTH, WIDTH)
    net_assembly(stock, WIDTH)
    reference, reference_parts = stock.finish("ART002_Playing_Assembly")

    frame = Builder()
    base(frame)
    apron(frame)
    frame_root, frame_parts = frame.finish("Frame_Measurement")

    builder = Builder()
    top_slab(builder, LENGTH, WIDTH)
    net_assembly(builder, WIDTH)
    base(builder)
    apron(builder)
    # Net-cord sensor housing keys into the near post below the tape.
    builder.box("Rubber", (.014, -.916, .845), (.051, .027, .035))
    root, children = builder.finish(NAME)
    paint = bpy.data.materials[FRAME]
    paint.diffuse_color = MATS[FRAME]
    shader = paint.node_tree.nodes["Principled BSDF"]
    shader.inputs["Roughness"].default_value = .35
    for ob in children:
        ob.data.materials[0].diffuse_color = MATS[ob.data.materials[0].name]

    record = measure(root, reference, frame_parts)
    for temp in (reference, *reference_parts, frame_root, *frame_parts):
        bpy.data.objects.remove(temp, do_unlink=True)
    for mesh in list(bpy.data.meshes):
        if mesh.users == 0:
            bpy.data.meshes.remove(mesh)

    REPORT.write_text(json.dumps(record, indent=2) + "\n")
    assert record["blender_asset_qa"]["pass"], record["blender_asset_qa"]["errors"]
    assert export_asset.run(preset="unity", objects=[root.name], out=str(FBX), no_anim=True)["ok"]

    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == "VIEW_3D":
                space = area.spaces.active
                space.shading.color_type = "MATERIAL"
                space.region_3d.view_location = (0, 0, .45)
                space.region_3d.view_distance = 4.5
                space.region_3d.view_rotation = Vector((.64, -1, .52)).to_track_quat("Z", "Y")
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(BLEND))
    record["file_bytes"] = {"fbx": FBX.stat().st_size, "blend": BLEND.stat().st_size}
    REPORT.write_text(json.dumps(record, indent=2) + "\n")


def nearest_error(source, target):
    index = KDTree(len(target))
    for i, point in enumerate(target):
        index.insert(point, i)
    index.balance()
    return max(index.find(point)[2] for point in source)


def verify_fbx():
    bpy.ops.wm.open_mainfile(filepath=str(BLEND))
    bpy.context.view_layer.update()
    source = parts(bpy.data.objects[NAME])
    reference = {name: points([ob]) for name, ob in source.items()}
    for datablocks in (bpy.data.objects, bpy.data.meshes, bpy.data.materials):
        for block in list(datablocks):
            datablocks.remove(block)
    assert bpy.ops.import_scene.fbx(filepath=str(FBX)) == {"FINISHED"}
    bpy.context.view_layer.update()

    record = json.loads(REPORT.read_text())
    root = bpy.data.objects[NAME]
    assert root.type == "EMPTY" and vec(root.matrix_world.translation) == record["pivot_xyz_m"]
    assert set(bpy.context.scene.objects) == {root, *root.children}
    assert sorted(ob.name for ob in root.children) == record["children"]
    imported = parts(root)
    assert sorted(imported) == record["materials"]
    assert all(len(ob.material_slots) == 1 for ob in root.children)
    assert sum(len(p.vertices)-2 for ob in root.children for p in ob.data.polygons) == record["triangles"]
    worst = 0
    for name, ob in imported.items():
        pts = points([ob])
        expected = reference[name]
        assert len(pts) == len(expected), name
        worst = max(worst, nearest_error(pts, expected), nearest_error(expected, pts))
    assert worst < .00001, worst
    qa = qa_check.run(objects=record["children"], profile="game", uv=False)
    assert qa["pass"], qa["errors"]
    record["fbx_round_trip"] = {
        "pass": True,
        "max_vertex_position_error_m": worst,
        "blender_asset_qa": qa,
    }
    REPORT.write_text(json.dumps(record, indent=2) + "\n")
    print(f"FBX hierarchy, materials, triangles and game QA pass. Max vertex error {worst:.9f} m.",
          flush=True)


def run_and_exit(action):
    # The portable Blender build can hang in audio/add-on teardown in headless mode.
    try:
        action()
    except Exception:
        traceback.print_exc()
        code = 1
    else:
        code = 0
    sys.stdout.flush()
    sys.stderr.flush()
    os._exit(code)


if __name__ == "__main__":
    run_and_exit(verify_fbx if "--verify-fbx" in sys.argv else build)
