"""Re-import and verify the ART-012 FBXs, one model at a time.

    blender -b TournamentHall.blend -t 2 --python-exit-code 1 -P scripts/check_fbx.py
"""
import json
from pathlib import Path
import sys

import bpy

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from build_tournament_hall import MODEL_SPECS, ROOT, measure, points, run_and_exit, verify_geometry
sys.path.insert(0, str(ROOT.parent / "RepairProps/scripts"))
from check_exports import max_error as nearest_vertex_error


def verify():
    path = ROOT/"review/qa.json"
    report = json.loads(path.read_text())
    folder = ROOT/"export"
    assert {file.stem for file in folder.glob("*.fbx")} == set(MODEL_SPECS)
    for name in MODEL_SPECS:
        bpy.data.collections[name].hide_viewport = False
    bpy.context.view_layer.update()
    source = {part.name: points(part)
              for name in MODEL_SPECS for part in bpy.data.objects[name].children}
    for name, spec in MODEL_SPECS.items():
        for datablocks in (bpy.data.objects, bpy.data.meshes, bpy.data.materials):
            for datablock in list(datablocks):
                datablocks.remove(datablock)
        result = bpy.ops.import_scene.fbx(filepath=str(folder/f"{name}.fbx"))
        assert result == {"FINISHED"}, (name, result)
        root = bpy.data.objects[name]
        assert set(bpy.context.scene.objects) == {root, *root.children}
        actual = measure(root, spec)
        verify_geometry(actual)
        assert not actual["qa"]["warnings"], actual["qa"]["warnings"]
        expected = report["models"][name]
        for field in ("children", "triangles", "dimensions_m", "bounds_xyz_m", "pivot", "materials"):
            assert actual[field] == expected[field], (name, field, actual[field], expected[field])
        worst = 0
        for part in root.children:
            original, imported = source[part.name], points(part)
            assert len(original) == len(imported), part.name
            worst = max(worst, nearest_vertex_error(original, imported),
                        nearest_vertex_error(imported, original))
        assert worst < .00001, (name, worst)
        expected["fbx_round_trip"] = dict(pass_all=True, max_vertex_position_error_m=worst,
                                           qa=actual["qa"])
        print(f"FBX OK {name}, maximum vertex position error {worst:.9f} m", flush=True)
    report["fbx_round_trip_pass_all"] = True
    path.write_text(json.dumps(report, indent=2)+"\n")


if __name__ == "__main__":
    run_and_exit(verify)
