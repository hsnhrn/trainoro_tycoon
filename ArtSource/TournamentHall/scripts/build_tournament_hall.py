"""Build the six tournament furnishings from MODEL_SPECS in headless Blender.

    blender -b -t 2 --python-exit-code 1 -P scripts/build_tournament_hall.py

The source uses Blender coordinates in metres (X across, -Y front, Z up).
"""
import json
import math
from pathlib import Path
import sys

import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[1]
sys.dont_write_bytecode = True
sys.path.insert(0, str(ROOT.parent / "RepairProps/scripts"))
from build_repair_props import (
    ACCENT, METAL, RUBBER, WHITE, Item, export_asset, extrude_xz,
    flat_material, materials, qa_check, run_and_exit, verify_geometry,
)

WOOD, GLASS, SEAT, BARRIER, GOLD = "Wood", "Glass", "Seat", "Barrier", "Gold"
FRONT = [0, -1, 0]
ROW_CENTRES = (-.70, 0, .70)
SEAT_CENTRES = (-1.12, -.56, 0, .56, 1.12)
WHITE_PANEL = {"size_xz_m": [1.6, .35], "face_y_m": -.012, "proud_m": .002}


def spectator_stand(b):
    frame = [(-1.05, 0), (1.05, 0), (1.05, .813), (.35, .813),
             (.35, .413), (-.35, .413), (-.35, .013), (-1.05, .013)]
    b.loft(METAL, [[(x, y, z) for y, z in frame] for x in (-1.5, 1.5)])
    for row, y in enumerate(ROW_CENTRES):
        level = .02 + row*.4
        b.box(RUBBER, (0, y, level-.007), (2.976, .680, .014))
        for x in SEAT_CENTRES:
            z = level+.43
            b.box(METAL, (x, y+.034, level+.193), (.10, .145, .406))
            # The continuous closed shell has a flat central pan and rolled side bolsters.
            profile = [(-.207, -.022), (-.215, -.009), (-.196, 0), (.119, 0),
                       (.172, .035), (.218, .118), (.245, .132), (.263, .114),
                       (.206, .017), (.143, -.038), (-.176, -.038)]
            rings = []
            for offset, scale, rise in [(-.225, .86, .011), (-.133, 1, 0),
                                        (.133, 1, 0), (.225, .86, .011)]:
                rings.append([(x+offset, y+dy*scale, z+dz+rise) for dy, dz in profile])
            b.loft(SEAT, rings)

    for x in (-1.453, 1.453):
        stations = [(-.965, .02, .565), (-.330, .42, .945),
                    (.373, .82, 1.385), (.998, .82, 1.385)]
        for y, tread, top in stations:
            b.tube(METAL, (x, y, tread-.009), (x, y, top+.006), .013, n=6)
        for (y1, _, z1), (y2, _, z2), radius in zip(stations, stations[1:], (.016, .018, .014)):
            b.tube(METAL, (x, y1-.005, z1), (x, y2+.005, z2), radius, n=6)
    b.tube(METAL, (-1.472, .998, 1.378), (1.472, .998, 1.378), .019, n=8)


def court_barrier(b):
    # The legs key into the fabric's edge sleeves. Each T-foot is 60 mm deep.
    b.box(BARRIER, (0, 0, .392), (1.980, .020, .609))
    for x in (-.966, .966):
        b.box(METAL, (x, .001, .349), (.068, .030, .682))
        b.box(METAL, (x, 0, .009), (.058, .060, .018))
    b.box(WHITE, (0, -.009, .392), (1.6, .006, .35))


def scorer_table(b):
    b.pad(WOOD, 0, 0, .75, 1.2, .5, .036, .020)
    for x in (-.546, .546):
        for y in (-.198, .199):
            b.box(METAL, (x, y, .367), (.049, .045, .734))
        b.box(METAL, (x, 0, .133), (.041, .419, .031))
    for y in (-.155, .174):
        b.box(METAL, (0, y, .690), (1.129, .035, .064))
    # The modesty panel is set in behind the front legs and top apron.
    b.box(BARRIER, (0, -.155, .522), (1.113, .015, .318))
    b.box(RUBBER, (.123, .023, .756), (.351, .180, .018), bevel=.004)
    frame = [(-.062, .758), (.111, .758), (.052, .992), (.001, .992)]
    b.loft(RUBBER, [[(x, y, z) for y, z in frame] for x in (-.047, .293)])
    for side, (base, ridge) in [(-1, (-.062, .001)), (1, (.111, .052))]:
        bottom_z, top_z = .782, .979
        bottom_y, top_y = [base+(ridge-base)*(z-.758)/(.992-.758)
                           for z in (bottom_z, top_z)]
        card_side = [(bottom_y+side*.004, bottom_z), (top_y+side*.004, top_z),
                     (top_y-side*.004, top_z), (bottom_y-side*.004, bottom_z)]
        for x in (.041, .205):
            # Two blank card stacks per side, seated into the sloped frame.
            b.loft(WHITE, [[(xp, y, z) for y, z in card_side] for xp in (x-.073, x+.073)])
    b.tube(METAL, (-.030, .026, .987), (.277, .026, .987), .010, n=8)


def team_bench(b):
    b.pad(BARRIER, 0, -.018, .45, 2, .414, .074, .031)
    for x in (-.862, 0, .862):
        for y in (-.158, .149):
            b.box(METAL, (x, y, .194), (.045, .045, .388))
        b.box(METAL, (x, -.004, .380), (.034, .392, .048))
        b.box(METAL, (x, .190, .529), (.034, .057, .314))
    for y in (-.136, .121):
        b.box(METAL, (0, y, .357), (1.85, .039, .030))
    b.pad(BARRIER, 0, .174, .85, 1.97, .102, .220, .047)


def cup(b, x, y, z, height, radius, handles, foot):
    # One lathed shell forms the stem, bowl, and recessed inner wall.
    shape = [(0, .61), (.055, .71), (.115, .65), (.142, .35),
             (.24, .20), (.40, .25), (.46, .44), (.60, .71),
             (.83, .91), (1, 1), (.978, .86), (.81, .78), (.56, .48)]
    rings = [[(x+r*radius*math.cos(i*math.tau/10), y+r*radius*math.sin(i*math.tau/10),
               z+level*height) for i in range(10)] for level, r in shape]
    mesh = b.bm(GOLD)
    start = len(mesh.faces)
    b.loft(GOLD, rings)
    for face in list(mesh.faces)[start:]:
        face.smooth = len(face.verts) == 4

    if handles:
        for side in (-1, 1):
            contour = [( .83, .90), (1.21, .92), (1.44, .85), (1.39, .70),
                       (1.06, .55), (.62, .53), (.65, .61), (1.05, .65),
                       (1.23, .74), (1.25, .82), (.83, .82)]
            extrude_xz(b, GOLD, [(x+side*a*radius, z+h*height) for a, h in contour],
                       y-.009, y+.009)
    b.box(foot, (x, y, z-.010), (radius*1.65, radius*1.43, .035), bevel=.006)


def trophy_cabinet(b):
    b.box(WOOD, (0, .01, .058), (1.16, .43, .116), bevel=.009)
    b.box(WOOD, (0, .200, .978), (1.146, .046, 1.77))
    for x in (-.567, .567):
        b.box(WOOD, (x, 0, .975), (.054, .433, 1.745), bevel=.005)
    b.box(WOOD, (0, 0, 1.864), (1.20, .45, .072), bevel=.006)
    for z in (.131, 1.794):
        b.box(WOOD, (0, -.165, z), (1.128, .106, .065), bevel=.004)
    for x in (-.544, .544):
        b.box(WOOD, (x, -.196, .97), (.036, .054, 1.636))
    for x in (-.27, .27):
        b.box(GLASS, (x, -.193, .969), (.536, .009, 1.641))
    for x in (-.028, .027):
        b.box(METAL, (x, -.207, .955), (.016, .025, .103), bevel=.003)

    for z in (.480, .890, 1.307):
        b.box(GLASS, (0, -.003, z), (1.105, .351, .013))
        for x in (-.527, .527):
            b.box(METAL, (x, .016, z-.016), (.053, .228, .022))
        # Bright edges make the three clear shelves readable against the back.
        b.box(GLASS, (0, -.178, z+.003), (1.102, .014, .016))

    cup(b, -.241, -.024, 1.331, .338, .121, True, WOOD)
    cup(b, .246, -.028, 1.331, .252, .089, False, WOOD)
    cup(b, .229, -.030, .914, .287, .115, True, WOOD)
    cup(b, -.201, -.020, .504, .275, .097, True, WOOD)
    b.box(WOOD, (-.242, -.005, .910), (.236, .145, .038), bevel=.008)
    shield = [(-.107, .026), (-.093, .164), (0, .190), (.093, .164),
              (.107, .026), (.077, -.022), (0, -.067), (-.077, -.022)]
    extrude_xz(b, GOLD, [(x-.242, z+.989) for x, z in shield], -.041, -.006)


DIGITS = {
    1: [(-.062,-.064), (-.016,-.064), (-.016,.047), (-.054,.024),
        (-.054,.058), (-.011,.086), (.018,.086), (.018,-.064),
        (.057,-.064), (.057,-.090), (-.062,-.090)],
    2: [(-.076,.042), (-.076,.064), (-.055,.084), (.052,.084), (.073,.063),
        (.073,.019), (-.043,-.050), (-.043,-.065), (.075,-.065),
        (.075,-.090), (-.076,-.090), (-.076,-.037), (.041,.033),
        (.041,.052), (.030,.057), (-.040,.057), (-.047,.042)],
    3: [(-.074,.058), (-.052,.085), (.051,.085), (.074,.063), (.074,.021),
        (.055,0), (.074,-.021), (.074,-.065), (.051,-.087), (-.053,-.087),
        (-.074,-.065), (-.074,-.043), (-.045,-.043), (-.039,-.060),
        (.033,-.060), (.045,-.049), (.045,-.026), (.032,-.015),
        (-.027,-.015), (-.027,.013), (.032,.013), (.045,.023),
        (.045,.047), (.033,.058), (-.037,.058), (-.045,.043), (-.074,.043)],
}


def winners_podium(b):
    for x, top, digit, scale in [(-.60, .28, 2, .91), (0, .40, 1, 1.14),
                                  (.60, .18, 3, .64)]:
        # A small reveal separates the three blocks and the red cap wraps the edges.
        outline = [(-.283, -.290), (.283, -.290), (.294, -.279), (.294, .285),
                   (.283, .296), (-.283, .296), (-.294, .285), (-.294, -.279)]
        b.loft(WHITE, [[(x+a, y, z) for a, y in outline] for z in (0, top-.018)])
        b.pad(ACCENT, x, 0, top, .600 if x else .592, .600, .023, .016)
        centre = (top-.022)/2
        extrude_xz(b, GOLD, [(x+a*scale, centre+z*scale) for a, z in DIGITS[digit]],
                   -.299, -.287)


MODEL_SPECS = {
    "SpectatorStand": (spectator_stand, (3, 2.1, 1.4), 2000, {METAL, RUBBER, SEAT}),
    "CourtBarrier": (court_barrier, (2, .06, .70), 150, {BARRIER, METAL, WHITE}),
    "ScorerTable": (scorer_table, (1.2, .5, .75), 600, {BARRIER, METAL, RUBBER, WHITE, WOOD}),
    "TeamBench": (team_bench, (2, .45, .85), 500, {BARRIER, METAL}),
    "TrophyCabinet": (trophy_cabinet, (1.2, .45, 1.90), 2500, {GLASS, GOLD, METAL, WOOD}),
    "WinnersPodium": (winners_podium, (1.8, .6, .40), 600, {ACCENT, GOLD, WHITE}),
}


def points(obj):
    return [obj.matrix_world @ vertex.co for vertex in obj.data.vertices]


def bounds(vertices):
    return [[round(fn(p[i] for p in vertices), 6) for i in range(3)] for fn in (min, max)]


def measure(root, spec):
    _, target, budget, expected_materials = spec
    bpy.context.view_layer.update()
    assert root.type == "EMPTY" and root.parent is None
    parts = sorted(root.children, key=lambda ob: ob.name)
    for obj in [root, *parts]:
        matrix = obj.matrix_world
        assert matrix.translation.length < 1e-5 and (matrix.to_scale()-Vector((1, 1, 1))).length < 1e-5
    assert all(len(part.material_slots) == 1 and part.name == f"{root.name}_{part.data.materials[0].name}"
               for part in parts)
    material_names = {part.data.materials[0].name for part in parts}
    assert material_names == expected_materials and len(parts) == len(material_names)
    faces = [face for part in parts for face in part.data.polygons]
    assert len(faces) <= budget and all(len(face.vertices) == 3 for face in faces), (root.name, len(faces))
    vertices = [p for part in parts for p in points(part)]
    low, high = bounds(vertices)
    size = [round(b-a, 6) for a, b in zip(low, high)]
    assert low[2] == 0 and all(abs(low[i]+high[i]) < .02 for i in (0, 1))
    landmarks = {}
    if root.name == "ScorerTable":
        desktop_z = bounds(points(bpy.data.objects["ScorerTable_Wood"]))[1][2]
        landmarks = {"desktop_top_z_m": desktop_z, "counter_height_above_desktop_m": round(high[2]-desktop_z, 6)}
    if root.name == "CourtBarrier":
        panel_low, panel_high = bounds(points(bpy.data.objects["CourtBarrier_White"]))
        cloth_y = bounds(points(bpy.data.objects["CourtBarrier_Barrier"]))[0][1]
        assert [round(panel_high[i]-panel_low[i], 6) for i in (0, 2)] == WHITE_PANEL["size_xz_m"]
        assert panel_low[1] == WHITE_PANEL["face_y_m"] and round(cloth_y-panel_low[1], 6) == WHITE_PANEL["proud_m"]
        landmarks = {"sponsor_panel": WHITE_PANEL}
    measured_body = [*size[:2], landmarks.get("desktop_top_z_m", size[2])]
    assert all(abs(a-b) <= .02 for a, b in zip(measured_body, target)), (root.name, size, target)
    names = [part.name for part in parts]
    result = qa_check.run(objects=names, profile="game", uv=False)
    print(root.name, size, len(faces), result["errors"], result["warnings"], flush=True)
    return dict(root=root.name, children=names,
                pivot={"origin_xyz_m": list(root.matrix_world.translation), "front_xyz": FRONT},
                bounds_xyz_m=[low, high], dimensions_m=size, target_body_dimensions_m=target,
                triangles=len(faces), triangle_budget=budget, materials=sorted(material_names),
                material_count=len(material_names), texture_count=0, landmarks=landmarks, qa=result)


def write_seats():
    from mathutils.bvhtree import BVHTree

    def mesh_surface(material):
        mesh = bpy.data.objects[f"SpectatorStand_{material}"]
        return BVHTree.FromPolygons(points(mesh), [list(f.vertices) for f in mesh.data.polygons],
                                    all_triangles=True)

    rubber, seat = mesh_surface(RUBBER), mesh_surface(SEAT)
    poses = []
    for row, y in enumerate(ROW_CENTRES, 1):
        for column, x in enumerate(SEAT_CENTRES, 1):
            down = (0, 0, -1)
            surface, normal, _, _ = seat.ray_cast((x, y, 2), down)
            assert normal.z > .999
            step, _, _, _ = rubber.ray_cast((x, y, 2), down)
            rise = round(surface.z-step.z, 6)
            assert .42 <= rise <= .45
            poses.append(dict(row=row, column=column,
                              position_xyz_m=[round(v, 6) for v in surface], forward_xyz=FRONT,
                              step_z_m=round(step.z, 6), height_above_step_m=rise))
    data = dict(model="SpectatorStand", coordinate_system="Blender model space, Z up, metres",
                row_order="Front to rear", column_order="Increasing X", seats=poses)
    (ROOT/"review/seats.json").write_text(json.dumps(data, indent=2)+"\n")


def build():
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    for mat in list(bpy.data.materials):
        bpy.data.materials.remove(mat)
    materials()
    flat_material(SEAT, (.03, .12, .45), .36)
    flat_material(BARRIER, (.02, .03, .10), .78)
    gold = flat_material(GOLD, (.85, .60, .15), .30)
    gold.node_tree.nodes["Principled BSDF"].inputs["Metallic"].default_value = .86
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1
    for folder in ("export", "review"):
        (ROOT/folder).mkdir(exist_ok=True)

    reports = {}
    for name, spec in MODEL_SPECS.items():
        b = Item(name)
        spec[0](b)
        root = b.finish()
        for part in root.children:
            for layer in list(part.data.uv_layers):
                part.data.uv_layers.remove(layer)
        reports[name] = measure(root, spec)
    report = dict(blender_version=bpy.app.version_string, qa_profile="game", uv_check=False,
                  uv_check_reason="Untextured flat materials without UV maps", models=reports,
                  total_triangles=sum(item["triangles"] for item in reports.values()))
    report_path = ROOT/"review/qa.json"
    report_path.write_text(json.dumps(report, indent=2)+"\n")
    for record in reports.values():
        verify_geometry(record)
        assert not record["qa"]["warnings"], record["qa"]["warnings"]
        file = ROOT/"export"/f"{record['root']}.fbx"
        assert export_asset.run(preset="unity", objects=[record["root"]], out=str(file), no_anim=True)["ok"]
        record["fbx_bytes"] = file.stat().st_size
    write_seats()

    bpy.ops.object.select_all(action="DESELECT")
    for name in MODEL_SPECS:
        root = bpy.data.objects[name]
        collection = bpy.data.collections.new(name)
        scene.collection.children.link(collection)
        for obj in [root, *root.children]:
            collection.objects.link(obj)
            for original in list(obj.users_collection):
                if original != collection:
                    original.objects.unlink(obj)
        collection.hide_viewport = name != "SpectatorStand"
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == "VIEW_3D":
                space = area.spaces.active
                space.shading.color_type = "MATERIAL"
                space.region_3d.view_location = (0, 0, .62)
                space.region_3d.view_distance = 5.5
                space.region_3d.view_rotation = Vector((.9, -1.6, 1)).to_track_quat("Z", "Y")
    bpy.context.preferences.filepaths.save_version = 0
    source = ROOT/"TournamentHall.blend"
    bpy.ops.wm.save_as_mainfile(filepath=str(source))
    report["source_bytes"] = source.stat().st_size
    report_path.write_text(json.dumps(report, indent=2)+"\n")


if __name__ == "__main__":
    run_and_exit(build)
