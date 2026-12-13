"""Blender -b RoomFurniture.blend -t 2 -P render_reviews.py. Review rig is temporary."""
import math
import sys
from pathlib import Path
import bpy
from mathutils import Vector

sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parent))
from build_furniture import HELD_PROPS, MODELS, ROOT, mesh_children, run_and_exit


def render():
    scene=bpy.context.scene
    scene.render.engine='CYCLES'
    scene.cycles.device='CPU'
    scene.cycles.samples=6
    scene.cycles.use_denoising=True
    scene.render.threads_mode='FIXED'
    scene.render.threads=2
    scene.render.resolution_percentage=100
    scene.render.image_settings.file_format='PNG'
    scene.render.image_settings.color_mode='RGB'
    scene.view_settings.view_transform='AgX'
    world=scene.world
    world.use_nodes=True
    world.node_tree.nodes['Background'].inputs[0].default_value=(.51,.56,.59,1)
    world.node_tree.nodes['Background'].inputs[1].default_value=.7
    cd=bpy.data.cameras.new('Review')
    camera=bpy.data.objects.new('Review',cd)
    scene.collection.objects.link(camera)
    scene.camera=camera
    cd.type='ORTHO'
    for pos,power,size in [((-3,-4,7),660,5),((4,.5,5),440,4)]:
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
    mat=bpy.data.materials.new('Review floor')
    mat.diffuse_color=(.36,.40,.42,1)
    ground.data.materials.append(mat)
    roots={n:bpy.data.objects[n] for n in MODELS}
    for name in HELD_PROPS:
        prop = bpy.data.objects.get(name)
        if prop is not None:
            for mesh in mesh_children(prop):
                mesh.hide_render = True

    def shot(name,models,offset,w,h):
        bpy.context.view_layer.update()
        points=[ob.matrix_world@v.co for r in models for ob in mesh_children(r) for v in ob.data.vertices]
        axis=Vector(offset).normalized()
        rot=(-axis).to_track_quat('-Z','Y')
        projected=[rot.inverted()@p for p in points]
        low,high=[Vector([fn(p[k] for p in projected) for k in range(3)]) for fn in (min,max)]
        centre=rot@((low+high)/2)
        camera.location=centre+5*axis
        camera.rotation_euler=rot.to_euler()
        cd.ortho_scale=max(high.x-low.x,(high.y-low.y)*w/h)*1.17
        scene.render.resolution_x=w
        scene.render.resolution_y=h
        scene.render.filepath=str(ROOT/'review'/f'{name}.png')
        bpy.ops.render.render(write_still=True)

    for name,r in roots.items():
        if '--overhead-only' in sys.argv:
            break
        if '--resume' in sys.argv and all((ROOT/'review'/f'{name}_{view}.png').is_file()
                                         for view in ('front','three_quarter','top')):
            continue
        r.location=(0,0,0)
        for n,other in roots.items():
            for child in mesh_children(other):
                child.hide_render=n!=name
        for suffix,axis in [('front',(0,-1,0)),('three_quarter',(.87,-1.45,.89)),('top',(0,0,1))]:
            if name=='ShowerStall' and suffix=='three_quarter':
                axis=(.46,-1.6,.89)
            ground.hide_render=suffix=='front'
            shot(name+'_'+suffix,[r],axis,560,480)
    # Single row at real relative scale, with a 45-degree sightline 5 m from centre.
    # Rotate the bike for an unobstructed view of its flywheel and saddle.
    ground.hide_render=False
    roots['ExerciseBike'].rotation_euler.z=math.radians(-38)
    bpy.context.view_layer.update()
    x=0
    for name,r in roots.items():
        local=[ob.matrix_world@v.co-r.matrix_world.translation
               for ob in mesh_children(r) for v in ob.data.vertices]
        left,right=min(v.x for v in local),max(v.x for v in local)
        r.location=(x-left,-(max(v.y for v in local)+min(v.y for v in local))/2,0)
        x+=right-left+.36
        for ob in mesh_children(r):
            ob.hide_render=False
    for r in roots.values():
        r.location.x-=(x-.36)/2
    for light in (o for o in scene.objects if o.type=='LIGHT'):
        light.data.size=9
        light.data.energy*=2.0
    shot('Overhead_Game_View',roots.values(),(.08,-1,math.sqrt(1.0064)),3360,640)


if __name__=='__main__':
    run_and_exit(render)
