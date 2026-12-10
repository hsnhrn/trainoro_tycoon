"""Re-import each ART-011 FBX, compare its source geometry, and run game QA.

Run Blender -b RepairProps.blend -t 2 --python-exit-code 1 -P <this script>.
"""
import json
import math
from pathlib import Path
import sys

import bpy
from mathutils.kdtree import KDTree

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from build_repair_props import MODEL_SPECS, ROOT, measure, run_and_exit, verify_geometry


def mesh_points(obj):
    return [obj.matrix_world @ vertex.co for vertex in obj.data.vertices]


def max_error(source, actual):
    tree = KDTree(len(source))
    for index, point in enumerate(source):
        tree.insert(point, index)
    tree.balance()
    return max(tree.find(point)[2] for point in actual)


def verify():
    path = ROOT/"review/qa.json"
    report = json.loads(path.read_text())
    exports = ROOT/"export"
    assert {file.stem for file in exports.glob("*.fbx")} == set(MODEL_SPECS)

    for name in MODEL_SPECS:
        bpy.data.collections[name].hide_viewport = False
    bpy.context.view_layer.update()
    source = {
        child.name: mesh_points(child)
        for name in MODEL_SPECS for child in bpy.data.objects[name].children
    }

    for name, spec in MODEL_SPECS.items():
        for objects in (bpy.data.objects, bpy.data.meshes, bpy.data.materials):
            for datablock in list(objects):
                objects.remove(datablock)
        result = bpy.ops.import_scene.fbx(filepath=str(exports/f"{name}.fbx"))
        assert result == {"FINISHED"}, (name, result)
        root = bpy.data.objects[name]
        expected = report["models"][name]
        assert root.type == "EMPTY" and root.parent is None
        assert set(bpy.context.scene.objects) == {root, *root.children}
        assert sorted(obj.name for obj in root.children) == expected["children"]
        assert all(obj.type == "MESH" and len(obj.material_slots) == 1 and
                   obj.name == f"{name}_{obj.data.materials[0].name}" for obj in root.children)
        actual = measure(root, spec, source_axes=False)
        verify_geometry(actual)
        assert actual["triangles"] == expected["triangles"]
        assert all(len(face.vertices) == 3 for obj in root.children for face in obj.data.polygons)
        assert all(abs(a-b) < .00001 for row_a, row_b in zip(actual["bounds_xyz_m"], expected["bounds_xyz_m"])
                   for a, b in zip(row_a, row_b))
        worst = 0
        for child in root.children:
            original, imported = source[child.name], mesh_points(child)
            assert len(original) == len(imported), child.name
            worst = max(worst, max_error(original, imported), max_error(imported, original))
        assert worst < .00001, (name, worst)
        expected["fbx_round_trip"] = dict(
            pass_all=True, max_vertex_position_error_m=worst, bounds_xyz_m=actual["bounds_xyz_m"],
            blender_import_root_euler_xyz_deg=[round(math.degrees(a), 4) for a in root.rotation_euler],
            qa=actual["qa"],
        )
        print(f"FBX OK {name}, maximum vertex position error {worst:.9f} m", flush=True)

    report["fbx_round_trip_pass_all"] = True
    path.write_text(json.dumps(report, indent=2)+"\n")


if __name__ == "__main__":
    run_and_exit(verify)
