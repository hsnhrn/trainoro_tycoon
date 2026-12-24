"""STAFF-004: rebuild only the café counter (back bar + staff aisle) in RoomFurniture.blend and export it."""
from pathlib import Path
import json
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import bpy
from mathutils import Matrix
import build_furniture as furniture


def main():
    blend = furniture.ROOT / 'RoomFurniture.blend'
    bpy.ops.wm.open_mainfile(filepath=str(blend))
    bpy.context.preferences.filepaths.save_version = 0
    name = 'CafeCounter'
    old = bpy.data.objects.get(name)
    layout = old.matrix_world.copy() if old is not None else Matrix.Identity(4)
    if old is not None:
        for obj in [*old.children_recursive, old]:
            mesh = obj.data if obj.type == 'MESH' else None
            bpy.data.objects.remove(obj, do_unlink=True)
            if mesh is not None and not mesh.users:
                bpy.data.meshes.remove(mesh)
    make, goal = furniture.MODELS[name]
    b = furniture.Furniture(name)
    make(b)
    root = b.finish()
    parts = furniture.mesh_children(root)
    qa = furniture.qa_check.run(objects=[o.name for o in parts], profile='game')
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ v.co for o in parts for v in o.data.vertices]
    lo, hi = [[round(fn(p[k] for p in pts), 5) for k in range(3)] for fn in (min, max)]
    dims = [round(h-l, 5) for l, h in zip(lo, hi)]
    tris = sum(len(o.data.polygons) for o in parts)
    mats = sorted({o.data.materials[0].name for o in parts})
    boundary = sum(o['boundary_edges'] for o in qa['objects'].values())
    nonmanifold = sum(o['nonmanifold_edges'] for o in qa['objects'].values())
    ok = (all(abs(d-g) <= .05001 for d, g in zip(dims, goal)) and lo[2] >= 0 and abs(lo[0]+hi[0]) < .001
          and abs(hi[1]) < .003 and tris <= 3200 and len(mats) <= 4)
    path = furniture.ROOT / 'export' / f'{name}.fbx'
    report = dict(dimensions_m=dims, bounds_xyz=[lo, hi], triangles=tris, materials=mats, landmarks_m=b.landmarks,
                  staff_aisle_depth_m=[.25, 1.30], within_limits=ok, qa_pass=qa['pass'], errors=qa['errors'],
                  warnings=qa['warnings'], boundary_edges=boundary, nonmanifold_edges=nonmanifold)
    print('CHECK', name, dims, tris, mats, ok, qa['errors'], qa['warnings'], boundary, nonmanifold, flush=True)
    (furniture.ROOT / 'review/qa_staff004.json').write_text(json.dumps({name: report}, indent=2) + '\n')
    assert ok and qa['pass'] and not boundary and not nonmanifold, report
    assert furniture.export_furniture(root, path)['ok']
    root.matrix_world = layout
    bpy.ops.wm.save_as_mainfile(filepath=str(blend))


if __name__ == '__main__':
    furniture.run_and_exit(main)
