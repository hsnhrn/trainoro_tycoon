"""Round-trip the generated FBXs and verify them against review/qa.json.

Run Blender -b -t 2 -P scripts/check_exports.py after build_club_items.py exits.
"""
import json
import sys
from pathlib import Path

import bpy

sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parent))
from build_club_items import ROOT, mesh_children, run_and_exit


def verify():
    path=ROOT/'review/qa.json'
    report=json.loads(path.read_text())
    models=report['models']
    found={file.stem for file in (ROOT/'export').glob('*.fbx')}
    assert found==set(models), f'FBX set differs from build spec: {found ^ set(models)}'
    for name,item in models.items():
        for obj in list(bpy.data.objects):
            bpy.data.objects.remove(obj,do_unlink=True)
        for mesh in list(bpy.data.meshes):
            bpy.data.meshes.remove(mesh)
        for mat in list(bpy.data.materials):
            bpy.data.materials.remove(mat)
        outcome=bpy.ops.import_scene.fbx(filepath=str(ROOT/'export'/f'{name}.fbx'))
        assert outcome=={'FINISHED'}, (name,outcome)
        root=bpy.data.objects.get(name)
        assert root and root.type=='EMPTY' and root.parent is None, name
        assert root.location.length<.0001, (name,list(root.location))
        parts=mesh_children(root)
        assert len(bpy.context.scene.objects)==1+len(root.children_recursive), name
        assert {o.name for o in parts}==set(item['children']), name
        assert all(o.type=='MESH' and len(o.data.materials)==1 and
                   o.name==f'{o.parent.name}_{o.data.materials[0].name}' for o in parts), name
        bpy.context.view_layer.update()
        points=[o.matrix_world@v.co for o in parts for v in o.data.vertices]
        bounds=[[round(fn(p[i] for p in points),5) for i in range(3)] for fn in (min,max)]
        assert all(abs(a-b)<.0001 for row,expected in zip(bounds,item['bounds_xyz'])
                   for a,b in zip(row,expected)), (name,bounds,item['bounds_xyz'])
        assert all(len(p.vertices)==3 for o in parts for p in o.data.polygons), name
        assert sum(len(o.data.polygons) for o in parts)==item['triangles'], name
        item['fbx_round_trip_pass']=True
        print('FBX OK',name,len(parts),bounds,flush=True)
    report['fbx_round_trip_pass_all']=True
    path.write_text(json.dumps(report,indent=2)+'\n')


if __name__=='__main__':
    run_and_exit(verify)
