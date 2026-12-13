"""ART-013 prop geometry, QA, Unity FBX export and round-trip verification."""
import json
import math
from pathlib import Path
import sys

import bpy
from mathutils import Matrix, Vector
from mathutils.kdtree import KDTree

ROOT = Path(__file__).resolve().parents[1]
sys.dont_write_bytecode = True
sys.path.insert(0, str(ROOT.parent / "RepairProps/scripts"))
from build_repair_props import Item, materials, flat_material, chamfered_box, qa_check, export_asset, run_and_exit

M, W, R, WHITE, RED, YELLOW, BRICK = "Metal", "Wood", "Rubber", "White", "Accent", "SiteYellow", "Brick"
DRUM_PIVOT = Vector((.075, 0, .906))
DRUM_AXIS = Vector((.67, 0, .7424)).normalized()
ATTACHMENT_AXES = Matrix.Rotation(math.pi/2, 4, "X")
SIGN_FACE = {"x": [-.448, .448], "y": -.043, "z": [.902, 1.398]}
HAT_OFFSETS = {"Staff_A": (0, .076, .025), "Staff_B": (0, .072, .022)}
HAT_PITCH = {"Staff_A": 0, "Staff_B": 9}


def beam(b, material, a, end, width, depth):
    a, end = Vector(a), Vector(end)
    axis = end-a
    transform = Matrix.Translation((a+end)/2) @ axis.to_track_quat("Z", "Y").to_matrix().to_4x4()
    b.box(material, (0, 0, 0), (width, depth, axis.length), transform)


def scaffold(b):
    # The two neighboring bays each contribute one half of a standard.
    for side in (-1, 1):
        for y in (-.725, -.025):
            b.loft(M, [[(side*(1-.025*math.sin(math.pi*i/4)),
                         y+.025*math.cos(math.pi*i/4), z)
                        for i in range(5)] for z in (0, 2)])
    for y in (-.725, -.025):
        for z in (.22, 1.72):
            b.tube(M, (-.985, y, z), (.985, y, z), .018, n=6)
    for x in (-.97, .97):
        for z in (.244, 1.735):
            b.tube(M, (x, -.725, z), (x, -.025, z), .019, n=6)
    b.tube(M, (-.965, -.706, .247), (.965, -.706, 1.713), .016, n=6)
    for y in (-.622, -.458, -.294, -.130):
        b.box(W, (0, y, 1.771), (1.994, .157, .044))
    b.box(W, (0, -.713, 1.842), (1.990, .030, .108))


def barrier(b):
    for x in (-.72, .72):
        b.box(R, (x, 0, .047), (.25, .6, .094))
        b.box(RED, (x, 0, .325), (.082, .089, .52))
    chamfered_box(b, RED, [(.41, .97, .045), (.455, 1, .051),
                            (1.055, 1, .051), (1.1, .958, .045)], .026)
    for y in (-.052, .052):
        for x in (-.75, -.25, .25, .75):
            b.box(WHITE, (x, y, .923), (.246, .008, .124))
        for x in (-.84, .84):
            b.box(RED, (x, y, .515), (.22, .016, .045))


def pallet(b):
    for x in (-.402, 0, .402):
        b.box(W, (x, 0, .039), (.128, 1, .078))
    for y in (-.253, .253):
        b.box(W, (0, y, .100), (1, .476, .049))
    for tier in range(5):
        for row in range(2):
            for col in range(3):
                x, y = ((col-1)*.31, (row-.5)*.466)
                if tier % 2:
                    x, y = y, -x
                    size = (.457, .302, .139)
                else:
                    size = (.302, .457, .139)
                setback = .989 if tier in (1, 3) else 1.008
                b.box(BRICK, (x*setback, y*setback, .183+tier*.136),
                      (size[0]*setback, size[1]*setback, size[2]))
    for x in (-.29, .29):
        b.box(R, (x, 0, .795), (.030, .971, .010))
        for y in (-.477, .477):
            b.box(R, (x, y, .445), (.030, .010, .697))


def mixer(b):
    b.tube(M, (-.31, -.312, .153), (-.31, .312, .153), .024, n=10)
    for sign in (-1, 1):
        y = sign*.292
        b.tube(R, (-.31, y-.058, .153), (-.31, y+.058, .153), .153, n=16)
        b.tube(M, (-.31, y+sign*.057, .153), (-.31, y+sign*.061, .153), .071, n=12)
        beam(b, M, (-.35, sign*.21, .16), (.37, sign*.22, .12), .060, .054)
        beam(b, M, (.34, sign*.22, .12), (.635, sign*.23, .62), .046, .046)
        beam(b, YELLOW, (-.29, sign*.22, .18), (-.16, sign*.21, .74), .073, .062)
    b.tube(R, (.635, -.245, .62), (.635, .245, .62), .034, n=10)
    b.box(R, (.365, 0, .047), (.16, .40, .094))
    b.box(M, (-.178, 0, .696), (.21, .49, .105), bevel=.014)
    b.box(YELLOW, (-.315, 0, .465), (.245, .24, .182), bevel=.021)
    for z in (.416, .446, .476, .506):
        b.box(R, (-.438, 0, z), (.010, .132, .011))
    b.tube(M, DRUM_PIVOT-.34*DRUM_AXIS, DRUM_PIVOT-.17*DRUM_AXIS, .063, n=12)


def drum(b):
    # Drum geometry lives in its spin coordinates. The recessed mouth stays open.
    profile = [(-.228, .100), (-.188, .216), (-.095, .296), (.056, .304),
               (.223, .222), (.303, .165), (.316, .176), (.341, .173),
               (.341, .143), (.297, .131), (.160, .190), (.015, .253),
               (-.076, .202), (-.146, .104)]
    rings = b.loft(YELLOW, [[(r*math.cos(i*math.tau/16), r*math.sin(i*math.tau/16), z)
                             for i in range(16)] for z, r in profile])
    for face in b.bm(YELLOW).faces:
        face.smooth = len(face.verts) == 4
    for side in (-1, 1):
        beam(b, M, (side*.12, -.15, -.087), (side*.055, -.16, .152), .031, .031)


def wheelbarrow(b):
    b.tube(R, (.466, -.056, .155), (.466, .056, .155), .155, n=16)
    b.tube(M, (.466, -.10, .155), (.466, .10, .155), .055, n=12)
    for side in (-1, 1):
        beam(b, M, (.465, side*.086, .155), (-.555, side*.255, .425), .032, .032)
        b.tube(R, (-.544, side*.254, .423), (-.699, side*.279, .464), .019, n=8)
        beam(b, M, (-.155, side*.194, .296), (-.305, side*.234, .018), .034, .032)
        beam(b, M, (-.305, side*.234, .018), (-.448, side*.236, .386), .034, .032)
        b.box(R, (-.306, side*.234, .013), (.067, .055, .026))
    # Galvanized tub with a rolled edge and a continuous inner floor.
    sections = [(.278, -.02, .285, .181), (.516, .023, .493, .313),
                (.553, .021, .504, .325), (.594, .016, .495, .321),
                (.596, .016, .471, .299), (.542, .021, .471, .292),
                (.302, -.02, .270, .166)]
    rings = []
    for z, x, a, d in sections:
        c = .070
        rings.append([(x+u, v, z) for u, v in [
            (-a+c, -d), (a-c, -d), (a, -d+c), (a, d-c), (a-c, d),
            (-a+c, d), (-a, d-c), (-a, -d+c)]])
    b.loft(M, rings)


def sign(b):
    for x in (-.381, .381):
        b.box(M, (x, .009, .544), (.037, .052, 1.070))
        b.box(R, (x, .009, .019), (.099, .32, .038))
    b.box(YELLOW, (0, -.013, 1.15), (1, .053, .60))
    b.box(WHITE, (0, -.034, 1.15), (.896, .018, .496))
    # Raised diagonal black hazard markings on the yellow frame.
    for base in (.856, 1.402):
        for i in range(5):
            x = -.460 + i*.206
            outline = [(x, base), (x+.052, base), (x+.090, base+.042), (x+.038, base+.042)]
            b.loft(R, [[(px, y, pz) for px, pz in outline] for y in (-.042, -.0385)])
    for x in (-.475, .475):
        for z in (1.006, 1.215):
            b.box(R, (x, -.040, z), (.036, .005, .050))


def hat(b):
    # Asset axes match the head-bone basis: Y up, Z forward.
    sections = [(.144, .032, .047, .007), (.122, .078, .094, .046),
                (.083, .103, .125, .085), (.016, .113, .145, .143),
                (.007, .118, .200, .152), (-.006, .117, .201, .151),
                (-.013, .108, .134, .141), (.044, .103, .127, .130),
                (.106, .084, .107, .077), (.134, .033, .049, .008)]
    rings = []
    for y, rx, front, back in sections:
        ring = []
        for i in range(16):
            angle = i*math.tau/16
            longitudinal = math.cos(angle)
            z = longitudinal*(front if longitudinal >= 0 else back)
            ring.append((rx*math.sin(angle), y, z))
        rings.append(ring)
    b.loft(YELLOW, rings)
    for face in b.bm(YELLOW).faces:
        face.smooth = len(face.verts) == 4


def hammer(b):
    chamfered_box(b, W, [(-.091, .011, .012), (-.083, .014, .016),
                           (.061, .010, .012), (.199, .008, .011),
                           (.219, .010, .013)], .004)
    b.box(M, (0, .005, .205), (.032, .056, .041), bevel=.006)
    b.tube(M, (0, .021, .208), (0, .065, .208), .0145, .017, n=8)
    b.tube(M, (0, .061, .2095), (0, .073, .2095), .018, n=8)
    claw = [(-.012, .222), (-.046, .221), (-.074, .207), (-.092, .185),
            (-.079, .187), (-.056, .194), (-.031, .196), (-.012, .195)]
    for x in (-.010, .010):
        b.loft(M, [[(x+offset, y, z) for y, z in claw] for offset in (-.0085, .0085)])


SPECS = {
    "ScaffoldBay": (scaffold, 700, (2, .75, 2)),
    "SiteBarrier": (barrier, 300, (2, .6, 1.1)),
    "BrickPallet": (pallet, 500, (1, 1, .8)),
    "CementMixer": (mixer, 1200, (1.2, .7, 1.3)),
    "Wheelbarrow": (wheelbarrow, 600, (1.4, .65, .6)),
    "SiteSign": (sign, 250, (1, None, 1.45)),
    "HardHat": (hat, 400, None),
    "Hammer": (hammer, 250, (None, .32, None)),
}


def mesh_parts(root):
    return [obj for obj in root.children_recursive if obj.type == "MESH"]


def points(obj):
    return [obj.matrix_world @ v.co for v in obj.data.vertices]


def measure(root, spec):
    parts = mesh_parts(root)
    cloud = [p for obj in parts for p in points(obj)]
    lo, hi = [[round(fn(p[i] for p in cloud), 6) for i in range(3)] for fn in (min, max)]
    size = [round(b-a, 6) for a, b in zip(lo, hi)]
    triangles = sum(len(obj.data.polygons) for obj in parts)
    _, budget, nominal = spec
    assert triangles <= budget, (root.name, triangles, budget)
    if nominal:
        tolerance = .13 if root.name in {"Wheelbarrow", "CementMixer"} else .004
        assert all(g is None or abs(s-g) <= tolerance for s, g in zip(size, nominal)), (root.name, size)
    if root.name not in {"Hammer", "HardHat"}:
        assert abs(lo[2]) < .00001, (root.name, lo)
    names = sorted(obj.name for obj in parts)
    if root.name == "Wheelbarrow":
        assert max(abs(lo[i]+hi[i]) for i in (0, 1)) < .00001
    for obj in parts:
        assert len(obj.material_slots) == 1
        assert obj.name == f"{obj.parent.name}_{obj.data.materials[0].name}"
        assert all(len(p.vertices) == 3 for p in obj.data.polygons)
    qa = qa_check.run(objects=names, profile="game", uv=False)
    print(root.name, size, triangles, qa["errors"], qa["warnings"], flush=True)
    return dict(triangles=triangles, budget=budget, dimensions_xyz_m=size, bounds_xyz_m=[lo, hi],
                children=sorted(obj.name for obj in root.children),
                mesh_children=names, materials=sorted({o.data.materials[0].name for o in parts}),
                textures=0, qa=qa)


def verify_exports(models):
    source = {obj.name: points(obj) for obj in bpy.context.scene.objects if obj.type == "MESH"}
    for name, result in models.items():
        bpy.ops.wm.read_homefile(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=str(ROOT/"export"/f"{name}.fbx"), use_anim=False)
        root = bpy.data.objects[name]
        assert root.type == "EMPTY" and root.parent is None and root.location.length < 1e-6
        assert sorted(obj.name for obj in root.children) == result["children"]
        parts = mesh_parts(root)
        assert sorted(obj.name for obj in parts) == result["mesh_children"]
        assert sum(len(obj.data.polygons) for obj in parts) == result["triangles"]
        error = 0
        for obj in parts:
            assert len(obj.material_slots) == 1
            assert obj.name == f"{obj.parent.name}_{obj.data.materials[0].name}"
            tree = KDTree(len(source[obj.name]))
            for i, point in enumerate(source[obj.name]):
                tree.insert(point, i)
            tree.balance()
            assert len(obj.data.vertices) == len(source[obj.name])
            error = max(error, *(tree.find(p)[2] for p in points(obj)))
        assert error < .00001, (name, error)
        result["fbx_max_vertex_error_m"] = error
        if name == "CementMixer":
            matrix = bpy.data.objects["CementMixer_Drum"].matrix_world
            assert (matrix.translation-DRUM_PIVOT).length < .00001
            assert ((matrix.to_3x3() @ Vector((0, 0, 1))).normalized()-DRUM_AXIS).length < .00001


def build():
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    for mat in list(bpy.data.materials):
        bpy.data.materials.remove(mat)
    materials()
    flat_material(YELLOW, (.9, .60, .02), .44)
    flat_material(BRICK, (.39, .116, .066), .88)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1
    for folder in ("export", "review"):
        (ROOT/folder).mkdir(exist_ok=True)
    results = {}
    for name, spec in SPECS.items():
        builder = Item(name)
        spec[0](builder)
        root = builder.finish()
        if name in {"HardHat", "Hammer"}:
            for obj in mesh_parts(root):
                obj.data.transform(ATTACHMENT_AXES)
        if name == "Wheelbarrow":
            vertices = [v for part in mesh_parts(root) for v in part.data.vertices]
            center_x = (min(v.co.x for v in vertices)+max(v.co.x for v in vertices))/2
            for v in vertices:
                v.co.x -= center_x
        if name == "CementMixer":
            moving = Item("CementMixer_Drum")
            drum(moving)
            pivot = moving.finish()
            pivot.parent = root
            pivot.location = DRUM_PIVOT
            pivot.rotation_mode = "QUATERNION"
            pivot.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(DRUM_AXIS)
        for obj in mesh_parts(root):
            for uv in list(obj.data.uv_layers):
                obj.data.uv_layers.remove(uv)
        bpy.context.view_layer.update()
        results[name] = measure(root, spec)
        file = ROOT/"export"/f"{name}.fbx"
        export = export_asset.run(preset="unity_skeletal" if name == "CementMixer" else "unity", objects=[name], out=str(file), no_anim=True)
        assert export["ok"], export
        results[name]["fbx_bytes"] = file.stat().st_size
        collection = bpy.data.collections.new(name)
        scene.collection.children.link(collection)
        for obj in [root, *root.children_recursive]:
            for old in list(obj.users_collection):
                old.objects.unlink(obj)
            collection.objects.link(obj)
    bpy.ops.object.select_all(action="DESELECT")
    for index, name in enumerate(SPECS):
        bpy.data.objects[name].location.x = index*2.35
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == "VIEW_3D":
                space = area.spaces.active
                space.shading.color_type = "MATERIAL"
                space.region_3d.view_location = (7.5, 0, .6)
                space.region_3d.view_distance = 15
                space.region_3d.view_rotation = Vector((.36, -1, .62)).to_track_quat("Z", "Y")
    bpy.context.preferences.filepaths.save_version = 0
    source = ROOT/"ConstructionSite.blend"
    bpy.ops.wm.save_as_mainfile(filepath=str(source))
    for name in SPECS:
        bpy.data.objects[name].location.x = 0
    bpy.context.view_layer.update()
    verify_exports(results)
    report = dict(blender=bpy.app.version_string, source_bytes=source.stat().st_size, models=results,
                  qa_profile="game", uv_check=False, uv_reason="Flat materials, no UV maps or textures",
                  sign_face=SIGN_FACE, hard_hat_head_offsets_xyz_m=HAT_OFFSETS, hard_hat_head_pitch_deg=HAT_PITCH,
                  drum_pivot_xyz_m=list(DRUM_PIVOT), drum_axis_xyz=list(DRUM_AXIS),
                  drum_local_spin_axis="+Z")
    (ROOT/"review/qa.json").write_text(json.dumps(report, indent=2)+"\n")
    assert all(item["qa"]["pass"] for item in results.values()), "See review/qa.json"


if __name__ == "__main__":
    run_and_exit(build)
