"""Render ART-010 using Blender -b ClubItems.blend -t 2 -P scripts/render_reviews.py.

Pass -- --resume to keep existing model views, or -- --overhead-only.
The camera, studio floor and lights only exist for this render process.
"""
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parent))
from build_club_items import MODELS, ROOT, mesh_children, run_and_exit


def setup(scene):
    scene.render.engine='CYCLES'
    scene.cycles.device='CPU'
    scene.cycles.samples=10
    scene.cycles.use_denoising=True
    scene.cycles.transparent_max_bounces=6
    scene.render.threads_mode='FIXED'
    scene.render.threads=2
    scene.render.resolution_percentage=100
    scene.render.image_settings.file_format='PNG'
    scene.render.image_settings.color_mode='RGB'
    scene.view_settings.view_transform='AgX'
    world=scene.world
    world.use_nodes=True
    bg=world.node_tree.nodes['Background']
    bg.inputs[0].default_value=(.51,.56,.59,1)
    bg.inputs[1].default_value=.68

    camera=bpy.data.objects.new('Review camera',bpy.data.cameras.new('Review camera'))
    scene.collection.objects.link(camera)
    camera.data.type='ORTHO'
    scene.camera=camera
    for pos,power,size in [((-3,-4,7),850,5),((4,.5,5),650,4),((1,3,6),520,3.8)]:
        data=bpy.data.lights.new('Softbox','AREA')
        data.energy=power
        data.shape='DISK'
        data.size=size
        ob=bpy.data.objects.new('Softbox',data)
        scene.collection.objects.link(ob)
        ob.location=pos
        ob.rotation_euler=(-ob.location).to_track_quat('-Z','Y').to_euler()
    bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.002))
    ground=bpy.context.object
    mat=bpy.data.materials.new('Studio floor')
    mat.diffuse_color=(.215,.25,.27,1)
    ground.data.materials.append(mat)
    return camera,ground


def render():
    scene=bpy.context.scene
    camera,ground=setup(scene)
    roots={name:bpy.data.objects[name] for name in MODELS}

    def shot(name,models,offset,w,h):
        bpy.context.view_layer.update()
        points=[ob.matrix_world@v.co for root in models for ob in mesh_children(root) for v in ob.data.vertices]
        axis=Vector(offset).normalized()
        rotation=(-axis).to_track_quat('-Z','Y')
        projected=[rotation.inverted()@p for p in points]
        low,high=[Vector([fn(p[k] for p in projected) for k in range(3)]) for fn in (min,max)]
        centre=rotation@((low+high)/2)
        camera.location=centre+5*axis
        camera.rotation_euler=rotation.to_euler()
        camera.data.ortho_scale=max(high.x-low.x,(high.y-low.y)*w/h)*1.20
        scene.render.resolution_x=w
        scene.render.resolution_y=h
        scene.render.filepath=str(ROOT/'review'/f'{name}.png')
        bpy.ops.render.render(write_still=True)

    views={'front':(0,-1,0),'three_quarter':(.82,-1.45,.87),'top':(0,0,1)}
    if '--overhead-only' not in sys.argv:
        for name,root in roots.items():
            root.location=(0,0,0)
            for other in roots.values():
                for child in mesh_children(other):
                    child.hide_render=other!=root
            for suffix,axis in views.items():
                stem=f'{name}_{suffix}'
                if '--resume' in sys.argv and (ROOT/'review'/f'{stem}.png').is_file():
                    continue
                ground.hide_render=suffix=='front'
                shot(stem,[root],axis,640,550)

    ground.hide_render=False
    roots['Treadmill'].rotation_euler.z=math.radians(-18)
    # Fit the single row orthographically at real relative scale from 5 m and 45 degrees down.
    bpy.context.view_layer.update()
    x=0
    gap=.28
    for root in roots.values():
        local=[ob.matrix_world@v.co-root.matrix_world.translation
               for ob in mesh_children(root) for v in ob.data.vertices]
        left,right=min(v.x for v in local),max(v.x for v in local)
        root.location=(x-left,-(max(v.y for v in local)+min(v.y for v in local))/2,0)
        x+=right-left+gap
        for ob in mesh_children(root):
            ob.hide_render=False
    for root in roots.values():
        root.location.x-=(x-gap)/2
    for index,x in enumerate((-8,-4,0,4,8)):
        data=bpy.data.lights.new(f'Row key {index+1}','AREA')
        data.shape='DISK'
        data.size=5
        data.energy=650
        ob=bpy.data.objects.new(data.name,data)
        scene.collection.objects.link(ob)
        ob.location=(x,-4,5)
        ob.rotation_euler=Vector((0,4,-5)).to_track_quat('-Z','Y').to_euler()
    shot('Overhead_Game_View',roots.values(),(.08,-1,math.sqrt(1.0064)),3840,600)


if __name__=='__main__':
    run_and_exit(render)
