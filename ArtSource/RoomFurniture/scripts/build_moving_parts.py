"""Rebuild ART-014 in the two existing asset blends, then export six static FBXs.

Run with Blender -b -noaudio -t 2 --python-exit-code 1 -P <this script>.
The builders keep their regular full-pack entry points.
"""
from pathlib import Path
import sys

import bpy
from mathutils import Matrix

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE), str(HERE.parents[1] / 'ClubItems/scripts')]
import build_furniture as furniture
import build_club_items as club


def replace(builder_type, name, make, path, layout):
    old = bpy.data.objects.get(name)
    if old is not None:
        layout = old.matrix_world.copy()
        for obj in [*old.children_recursive, old]:
            mesh = obj.data if obj.type == 'MESH' else None
            bpy.data.objects.remove(obj, do_unlink=True)
            if mesh is not None and not mesh.users:
                bpy.data.meshes.remove(mesh)
    builder = builder_type(name)
    make(builder)
    root = builder.finish()
    meshes = furniture.mesh_children(root)
    qa = furniture.qa_check.run(objects=[mesh.name for mesh in meshes], profile='game')
    print(name, qa['errors'], qa['warnings'], flush=True)
    assert qa['pass'], qa
    result = furniture.export_furniture(root, path)
    assert result['ok'], result
    root.matrix_world = layout


def main():
    before = furniture.ROOT / 'review/ART-014/before'
    assert all((before / f'{name}.fbx').is_file() for name in
               ['ExerciseBike', 'WeightBench', 'Rower', 'Treadmill'])
    packs = [
        (furniture, 'RoomFurniture', furniture.Furniture, ('ExerciseBike', 'WeightBench')),
        (club, 'ClubItems', club.Item, ('Rower', 'Treadmill')),
    ]
    for pack, filename, builder_type, names in packs:
        blend = pack.ROOT / f'{filename}.blend'
        bpy.ops.wm.open_mainfile(filepath=str(blend))
        bpy.context.preferences.filepaths.save_version = 0
        for name in names:
            replace(builder_type, name, pack.MODELS[name][0], pack.ROOT / 'export' / f'{name}.fbx',
                    Matrix.Identity(4))
        if pack is furniture:
            furniture.held_materials()
            for i, (name, (make, _)) in enumerate(furniture.HELD_PROPS.items()):
                replace(builder_type, name, make, pack.ROOT / 'export' / f'{name}.fbx',
                        Matrix.Translation(((i+1)*.2, -4.55, .08)))
        bpy.ops.wm.save_as_mainfile(filepath=str(blend))


if __name__ == '__main__':
    furniture.run_and_exit(main)
