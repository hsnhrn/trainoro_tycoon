"""Build the three ART-011 assets from MODEL_SPECS.

Run headless Blender with -b -t 2 --python-exit-code 1 -P <this script>.
The script writes the source, FBXs and game-profile QA report.
"""
import json
import math
from pathlib import Path
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

ROOT = Path(__file__).resolve().parents[1]
sys.dont_write_bytecode = True
sys.path.insert(0, str(ROOT.parent / "ClubItems/scripts"))
from build_club_items import Item, materials, qa_check, export_asset, run_and_exit

ACCENT, METAL, RUBBER, WHITE, CONE = "Accent", "Metal", "Rubber", "White", "Cone"


def flat_material(name, colour, roughness=.65):
    material = bpy.data.materials.new(name)
    material.diffuse_color = (*colour, 1)
    material.use_nodes = True
    shader = material.node_tree.nodes["Principled BSDF"]
    shader.inputs["Base Color"].default_value = material.diffuse_color
    shader.inputs["Roughness"].default_value = roughness
    return material


def chamfered_box(builder, mat, sections, corner, y=0):
    """Loft horizontal octagons through (height, half width, half depth)."""
    rings = []
    for z, x, d in sections:
        rings.append([(a, y+b, z) for a, b in [
            (-x+corner, -d), (x-corner, -d), (x, -d+corner), (x, d-corner),
            (x-corner, d), (-x+corner, d), (-x, d-corner), (-x, -d+corner),
        ]])
    builder.loft(mat, rings)


def extrude_xz(builder, mat, outline, front, back):
    builder.loft(mat, [[(x, y, z) for x, z in outline] for y in (front, back)])


def toolbox(builder):
    # The pressed lower bin defines the footprint. Its rolled lip supports two tray tiers.
    chamfered_box(builder, ACCENT, [
        (0, .211, .095), (.010, .219, .103), (.075, .222, .108),
        (.082, .225, .110), (.094, .225, .110), (.097, .221, .106),
    ], .016)
    chamfered_box(builder, METAL, [(.092, .208, .100), (.153, .208, .100)], .014)
    chamfered_box(builder, ACCENT, [
        (.103, .218, .105), (.109, .223, .109), (.128, .223, .109), (.132, .218, .105),
    ], .014)
    chamfered_box(builder, ACCENT, [
        (.139, .219, .105), (.144, .224, .108), (.163, .224, .108),
    ], .014)

    # Paired lids leave a narrow reveal; the frame behind the reveal is dark steel.
    for y in (-.054, .054):
        chamfered_box(builder, ACCENT, [
            (.158, .219, .051), (.166, .223, .054), (.178, .221, .052), (.184, .212, .046),
        ], .011, y=y*1.04)
    for x in (-.135, .135):
        builder.box(METAL, (x, -.104, .146), (.036, .012, .052), bevel=.003)
        builder.box(METAL, (x, -.109, .142), (.025, .009, .029))
    for side in (-1, 1):
        # The link straps sit against the end panels and bridge the tray seams.
        for start_y, end_y in [(-.075, .001), (.072, .029)]:
            start = Vector((0, start_y, .075))
            end = Vector((0, end_y, .151))
            tr = Matrix.Translation(Vector((side*.223, 0, 0)) + (start+end)/2)
            tr @= Matrix.Rotation(-math.atan2(end.y-start.y, end.z-start.z), 4, "X")
            builder.box(METAL, (0, 0, 0), (.006, .016, (end-start).length+.010), tr)
        for y, z in [(-.075, .075), (.001, .151), (.072, .075), (.029, .151)]:
            builder.tube(METAL, (side*.221, y, z), (side*.230, y, z), .004, n=6)

    # Upright folding bail, with the pivot ends embedded in low saddles.
    for x in (-.084, .084):
        builder.box(METAL, (x, 0, .183), (.032, .061, .016))
        builder.tube(METAL, (x-.019, 0, .191), (x+.019, 0, .191), .007, n=8)
    extrude_xz(builder, METAL, [
        (-.093, .187), (-.093, .217), (-.086, .233), (-.073, .240),
        (.073, .240), (.086, .233), (.093, .217), (.093, .187),
        (.077, .187), (.077, .213), (.066, .223), (-.066, .223),
        (-.077, .213), (-.077, .187),
    ], -.010, .010)


def spanner(builder):
    bm = builder.bm(METAL)
    count = 12
    ring_z = -.064
    # The ring's top segment joins directly to the shaft. Its inner contour is a real bore.
    angles = [math.radians(25+310*i/(count-1)) for i in range(count)]
    ring_radius_z = .016/abs(min(math.cos(a) for a in angles))
    ring_outer = [(.016*math.sin(a), ring_z+ring_radius_z*math.cos(a)) for a in angles]
    ring_inner = [(.0103*math.sin(a), ring_z+.0103*math.cos(a)) for a in angles]
    shaft_and_jaw = [
        (-.008, -.041), (-.008, .076), (-.013, .087), (-.020, .104),
        (-.019, .123), (-.010, .140), (-.003, .139), (-.008, .116),
        (-.001, .108), (.010, .106), (.022, .126), (.027, .122),
        (.025, .111), (.017, .094), (.010, .084), (.008, .073), (.008, -.041),
    ]
    sides = []
    for side in (-1, 1):
        def loop(points, distance):
            return [bm.verts.new((x, side*distance, z)) for x, z in points]
        outer = loop(ring_outer, .0045)
        inner = loop(ring_inner, .0045)
        # A shallow lead-in catches the light along the inside lip of the ring.
        bore = loop([(x*.89, ring_z+(z-ring_z)*.89) for x, z in ring_inner], .0028)
        jaw = loop(shaft_and_jaw, .0045)
        bm.faces.new((outer[-1], jaw[0], jaw[-1], outer[0]))
        bm.faces.new(jaw[1:-1])
        shaft = [jaw[0], jaw[1], jaw[-2], jaw[-1]]
        # A shallow forged shoulder gives the broad grip a highlight along each side.
        crown = loop([(-.0052, -.037), (-.0052, .070),
                      (.0052, .067), (.0052, -.037)], .0059)
        bm.faces.new(crown)
        for i in range(len(shaft)):
            j = (i+1) % len(shaft)
            bm.faces.new((shaft[i], shaft[j], crown[j], crown[i]))
        for i in range(count):
            j = (i+1) % count
            bm.faces.new((outer[i], outer[j], inner[j], inner[i]))
            bm.faces.new((inner[i], inner[j], bore[j], bore[i]))
        sides.append(([*outer, *jaw], bore))

    for front, back in zip(*sides):
        for i in range(len(front)):
            j = (i+1) % len(front)
            bm.faces.new((front[i], front[j], back[j], back[i]))


def circles(sections, sides=16):
    return [[(radius*math.cos(i*math.tau/sides), radius*math.sin(i*math.tau/sides), z)
             for i in range(sides)] for z, radius in sections]


def warning_cone(builder):
    chamfered_box(builder, RUBBER, [
        (0, .154, .154), (.006, .160, .160), (.031, .160, .160), (.038, .151, .151),
    ], .026)

    def radius(z):
        return .132 + (.031-.132)*(z-.055)/(.492-.055)

    orange = builder.loft(CONE, circles([
        (.027, .139), (.055, radius(.055)), (.492, radius(.492)), (.500, .025),
    ]))
    orange_wall = set(orange[1]+orange[2])
    for face in builder.bm(CONE).faces:
        face.smooth = all(vertex in orange_wall for vertex in face.verts)

    # Each band is a sealed annulus with its inner edge keyed into the cone.
    # The raised outside surface keeps the two materials from sharing a plane.
    bm = builder.bm(WHITE)
    for low, high in ((.261, .317), (.369, .420)):
        mid = (low+high)/2
        rings = [[bm.verts.new(point) for point in ring] for ring in circles([
            (low, radius(low)+.0023), (high, radius(high)+.0023), (mid, radius(mid)-.005),
        ])]
        for a, b in zip(rings, rings[1:]+rings[:1]):
            for i in range(len(a)):
                j = (i+1) % len(a)
                face = bm.faces.new((a[i], a[j], b[j], b[i]))
                face.smooth = a is rings[0]


MODEL_SPECS = {
    "Toolbox": (toolbox, (.45, .22, .24), 900, {ACCENT, METAL}),
    "Spanner": (spanner, (None, None, .22), 250, {METAL}),
    "WarningCone": (warning_cone, (.32, .32, .50), 400, {RUBBER, CONE, WHITE}),
}


def measure(root, spec, source_axes=True):
    _, target, budget, expected_materials = spec
    parts = sorted(root.children, key=lambda ob: ob.name)
    bpy.context.view_layer.update()
    identity = Matrix.Identity(4)
    for matrix in [root.matrix_world, *(ob.matrix_local for ob in parts)]:
        assert matrix.translation.length < .00001, matrix
        assert all(abs(value-1) < .00001 for value in matrix.to_scale()), matrix
        if source_axes:
            assert all(abs(matrix[i][j]-identity[i][j]) < .00001 for i in range(3) for j in range(3)), matrix
    points = [ob.matrix_world @ v.co for ob in parts for v in ob.data.vertices]
    lo, hi = [[round(fn(p[i] for p in points), 6) for i in range(3)] for fn in (min, max)]
    size = [round(b-a, 6) for a, b in zip(lo, hi)]
    triangle_count = sum(len(part.data.polygons) for part in parts)
    material_names = {part.data.materials[0].name for part in parts}
    assert triangle_count <= budget, (root.name, triangle_count, budget)
    assert material_names == expected_materials
    assert all(goal is None or abs(actual-goal) <= .02 for actual, goal in zip(size, target))
    pivot = dict(origin_xyz_m=list(root.matrix_world.translation))
    if root.name == "Spanner":
        grip = [p for p in points if abs(p.z) < .045]
        axes = [round(min(p[i] for p in grip)+max(p[i] for p in grip), 6) for i in (0, 1)]
        assert axes == [0, 0] and abs(lo[2]+.08) < .001 and hi[2] > 0
        pivot.update(grip_center_xyz_m=[value/2 for value in axes]+[0],
                     ring_end_z_m=lo[2], open_jaw_end_z_m=hi[2], flat_face_axes=["-Y", "+Y"])
    else:
        floor_points = [p for p in points if abs(p.z) < .000001]
        floor_center = [round((min(p[i] for p in floor_points)+max(p[i] for p in floor_points))/2, 6)
                        for i in (0, 1)]
        assert lo[2] == 0 and floor_center == [0, 0]
        pivot.update(floor_center_xyz_m=floor_center+[lo[2]])
        if root.name == "Toolbox":
            pivot["latch_front_axis"] = "-Y"

    names = [part.name for part in parts]
    result = qa_check.run(objects=names, profile="game", uv=False)
    print(root.name, size, triangle_count, result["errors"], result["warnings"], flush=True)
    return dict(root=root.name, children=names, pivot=pivot, bounds_xyz_m=[lo, hi],
                dimensions_m=size, target_dimensions_m=target, triangles=triangle_count,
                triangle_budget=budget, materials=sorted(material_names),
                material_count=len(material_names), texture_count=0, qa=result)


def verify_geometry(report):
    result = report["qa"]
    assert result["pass"] and not result["zfighting"] and not result["floating"], result["errors"]
    for part in result["objects"].values():
        assert not any(part[key] for key in ("boundary_edges", "nonmanifold_edges",
                       "inside_out_islands", "inconsistent_normals_edges", "duplicate_verts")), part


def main():
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    for mat in list(bpy.data.materials):
        bpy.data.materials.remove(mat)
    materials()
    flat_material(CONE, (1.0, .25, .02))
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1
    for folder in ("export", "review"):
        (ROOT/folder).mkdir(exist_ok=True)

    reports = {}
    for name, spec in MODEL_SPECS.items():
        builder = Item(name)
        spec[0](builder)
        root = builder.finish()
        for part in root.children:
            for uv_map in list(part.data.uv_layers):
                part.data.uv_layers.remove(uv_map)
        reports[name] = measure(root, spec)

    report_path = ROOT/"review/qa.json"
    report = dict(blender_version=bpy.app.version_string, qa_profile="game", uv_check=False,
                  uv_check_reason="Flat materials, zero textures or UV maps",
                  models=reports, total_triangles=sum(item["triangles"] for item in reports.values()))
    report_path.write_text(json.dumps(report, indent=2)+"\n")
    for item in reports.values():
        verify_geometry(item)
        file = ROOT/"export"/f"{item['root']}.fbx"
        assert export_asset.run(preset="unity", objects=[item["root"]], out=str(file), no_anim=True)["ok"]
        item["fbx_bytes"] = file.stat().st_size

    # Each collection uses its authored origin. Open the source with Toolbox visible.
    bpy.ops.object.select_all(action="DESELECT")
    for name in MODEL_SPECS:
        root = bpy.data.objects[name]
        parts = [root, *root.children]
        collection = bpy.data.collections.new(name)
        scene.collection.children.link(collection)
        for part in parts:
            for old_collection in list(part.users_collection):
                old_collection.objects.unlink(part)
            collection.objects.link(part)
        collection.hide_viewport = name != "Toolbox"
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == "VIEW_3D":
                space = area.spaces.active
                space.shading.color_type = "MATERIAL"
                space.region_3d.view_location = (0, 0, .19)
                space.region_3d.view_distance = 1.55
                space.region_3d.view_rotation = Vector((.9, -1.6, 1)).to_track_quat("Z", "Y")
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/"RepairProps.blend"))
    report["source_bytes"] = (ROOT/"RepairProps.blend").stat().st_size
    report_path.write_text(json.dumps(report, indent=2)+"\n")


if __name__ == "__main__":
    run_and_exit(main)
