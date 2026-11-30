"""CHAR-003 textured sheets, real-clip deformation reviews and mask previews.
Runner --user-prefs --blend <Name>.blend this.py -- --name <Name>.
With --lineup, append all seven saved export meshes and render common-scale lineups.
"""
import bpy,sys,math,json,os
from pathlib import Path
import numpy as np,OpenImageIO as oiio
from mathutils import Vector,Matrix
ROOT=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(Path(__file__).resolve().parent));from build_character import write_png
NAMES=['Member_A_v2','Member_B','Member_C','Member_D','Member_E','Coach_A','Coach_B']
def read_png(p):
    inp=oiio.ImageInput.open(str(p));a=inp.read_image(format=oiio.UINT8);inp.close();return np.asarray(a)
def setup():
    sc=bpy.context.scene;sc.render.engine='CYCLES';sc.cycles.samples=16;sc.cycles.use_denoising=True;sc.render.threads_mode='FIXED';sc.render.threads=4
    sc.render.resolution_x=640;sc.render.resolution_y=800;sc.render.resolution_percentage=100;sc.render.film_transparent=False
    sc.world=bpy.data.worlds.new('SportswearReviewWorld');sc.world.use_nodes=True;sc.world.node_tree.nodes.get('Background').inputs[0].default_value=(.16,.18,.21,1);sc.world.node_tree.nodes.get('Background').inputs[1].default_value=.65;sc.view_settings.view_transform='AgX'
    for loc,power,size in [((-3,-4,5),480,4),((3,-1,4),360,3),((0,3,4),440,3)]:
        d=bpy.data.lights.new('ReviewSoftbox','AREA');d.energy=power;d.shape='DISK';d.size=size;o=bpy.data.objects.new(d.name,d);sc.collection.objects.link(o);o.location=loc;o.rotation_euler=(Vector((0,0,1))-o.location).to_track_quat('-Z','Y').to_euler()
    d=bpy.data.cameras.new('ReviewCamera');o=bpy.data.objects.new(d.name,d);sc.collection.objects.link(o);sc.camera=o;d.type='ORTHO';return sc,o

def shot(sc,cam,file,pos,target,scale):
    cam.location=pos;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.ortho_scale=scale;sc.render.filepath=str(ROOT/'review'/file);bpy.ops.render.render(write_still=True)
def tinted(mesh,name,overlay=False):
    # Review-only masked texture; atlas/mask deliverables remain untouched.
    atlas=read_png(ROOT/'export'/name/(name+'_Atlas.png')).astype(float);mask=read_png(ROOT/'export'/name/(name+'_ClothMask.png')).astype(float)/255
    if mask.ndim==3:mask=mask[:,:,0]
    rgb=atlas[:,:,:3];value=rgb.max(axis=2)/255
    color=np.array([.85,.08,.065] if name.startswith('Coach') else [1.,.38,.04])
    if overlay:color=np.array([1.,.04,.65])
    rgb[:]=rgb*(1-mask[:,:,None])+value[:,:,None]*color*255*mask[:,:,None]
    p=ROOT/'review'/(name+('_MaskPreview.png' if overlay else '_RolePreview.png'));write_png(p,np.uint8(np.clip(atlas,0,255)))
    mat=mesh.data.materials[0].copy();mesh.data.materials.clear();mesh.data.materials.append(mat)
    for node in mat.node_tree.nodes:
        if node.type=='TEX_IMAGE':node.image=bpy.data.images.load(str(p),check_existing=False)
    return p

def reset(rig):
    rig.animation_data_clear()
    for b in rig.pose.bones:b.matrix_basis.identity()
    bpy.context.scene.frame_set(1);bpy.context.view_layer.update()
def sitting(rig):
    source=json.loads((ROOT/'review/sitting_pose_source.json').read_text())
    reset(rig)
    for b in rig.pose.bones:
        if b.name=='Root':continue
        key={'Root':'root','head':'Head'}.get(b.name,b.name)
        if key not in source['bones']:continue
        src=source['bones'][key];sr=Matrix(src['rest']);sp=Matrix(src['pose']);rest=b.bone.matrix_local
        pos=rest.translation.copy()
        if b.parent:pos=b.parent.matrix@b.parent.bone.matrix_local.inverted()@pos
        direction=(Vector(src['tail'])-Vector(src['head'])).normalized()
        # Humanoid height retarget: retain the sitting clip's calf direction while grounding court shoes.
        if b.name.startswith('thigh_'):
            side=b.name[-1];calf=rig.data.bones['calf_'+side]
            cs=source['bones']['calf_'+side];cd=(Vector(cs['tail'])-Vector(cs['head'])).normalized()
            kneeheight=rig.data.bones['foot_'+side].head_local.z+calf.length*abs(cd.z)
            hipheight=.48+pos.z-rig.pose.bones['pelvis'].head.z
            dz=max(-.6,min(.6,(kneeheight-hipheight)/b.bone.length))
            xy=math.sqrt(direction.x**2+direction.y**2);factor=math.sqrt(1-dz*dz)/max(xy,1e-6)
            direction=Vector((direction.x*factor,direction.y*factor,dz))
        restdirection=(b.bone.tail_local-b.bone.head_local).normalized()
        rot=restdirection.rotation_difference(direction)@rest.to_quaternion()
        m=rot.to_matrix().to_4x4();m.translation=pos;b.matrix=m
        bpy.context.view_layer.update()
    rig.location.y+=.33  # Actual game sitting clip places hips behind the seat's root point.
    hips=rig.matrix_world@rig.pose.bones['pelvis'].head
    rig.location.z+=.48-hips.z;bpy.context.view_layer.update()
    return {'clip':source['action'],'frame':source['frame'],'hips_world':list(rig.matrix_world@rig.pose.bones['pelvis'].head),'knees_world':[list(rig.matrix_world@rig.pose.bones['calf_'+s].head) for s in ['l','r']],'feet_world':[list(rig.matrix_world@rig.pose.bones['foot_'+s].head) for s in ['l','r']]}

def forehand(rig):
    reset(rig)
    with bpy.data.libraries.load(str(ROOT/'Member_A.blend'),link=False) as (src,dst):dst.actions=['TT_Rally_Forehand']
    action=dst.actions[0]
    if action is None:raise RuntimeError('Game forehand action missing')
    rig.animation_data_create();rig.animation_data.action=action
    if action.slots:rig.animation_data.action_slot=action.slots[0]
    frame=round(action.frame_range[0]+.40*(action.frame_range[1]-action.frame_range[0]));bpy.context.scene.frame_set(frame);bpy.context.view_layer.update()
    return {'clip':'TT_Rally_Forehand','frame':frame,'range':list(action.frame_range)}

def inspect_pose(mesh):
    """Report intersections between exposed skin triangles and garment triangles, by UV provenance."""
    from mathutils.bvhtree import BVHTree
    dg=bpy.context.evaluated_depsgraph_get();ev=mesh.evaluated_get(dg);me=ev.to_mesh();me.calc_loop_triangles();uv=me.uv_layers.active
    skin=[];cloth=[]
    for f in me.loop_triangles:
        uvs=[uv.data[i].uv for i in f.loops];u=sum(p.x for p in uvs)/3;v=sum(p.y for p in uvs)/3
        if u<.5 and v>.5:skin.append(tuple(f.vertices))
        elif u>.5 and (v>.5 or v<.25):cloth.append(tuple(f.vertices))
    verts=[v.co.copy() for v in me.vertices];st=BVHTree.FromPolygons(verts,skin,all_triangles=True);ct=BVHTree.FromPolygons(verts,cloth,all_triangles=True);pairs=st.overlap(ct)
    # Record anatomical positions so intended cuff intersections can be distinguished from poke-through.
    hits=[list(sum((verts[i] for i in skin[a]),Vector())/3) for a,b in pairs]
    ev.to_mesh_clear();return {'skin_garment_intersection_pairs':len(pairs),'skin_triangle_centers':hits[:80]}

def run_character(name):
    mesh=bpy.data.objects[name+'_Mesh'];rig=bpy.data.objects[name]
    for o in bpy.context.scene.objects:
        if o.type in ('MESH','ARMATURE'):o.hide_render=o not in [mesh,rig]
    sc,cam=setup();h=mesh.dimensions.z;target=(0,0,h*.49);files=[]
    if '--poses-only' not in sys.argv:
        for label,pos in [('front',(0,-5,h*.53)),('right',(5,0,h*.53)),('back',(0,5,h*.53)),('three_quarter',(4,-6,h*.75))]:
            file=name+'_'+label+'.png';shot(sc,cam,file,pos,target,h*1.16);files.append(file)
        arr=[read_png(ROOT/'review'/f) for f in files];write_png(ROOT/'review'/(name+'_sheet.png'),np.concatenate([np.concatenate(arr[:2],axis=1),np.concatenate(arr[2:],axis=1)],axis=0))
        original=mesh.data.materials[0];tinted(mesh,name,overlay=True);shot(sc,cam,name+'_mask_preview.png',(3,-5,h*.68),target,h*1.16);mesh.data.materials.clear();mesh.data.materials.append(original)
    rigloc=rig.location.copy();poses={};posefiles=[]
    for label,fn in [('sitting',sitting),('forehand',forehand)]:
        rig.location=rigloc;poses[label]=fn(rig);poses[label].update(inspect_pose(mesh));file=name+'_'+label+'.png';shot(sc,cam,file,(3,-5,2.5),(0,-.1,.85 if label=='sitting' else h*.49),h*1.22);posefiles.append(file)
    write_png(ROOT/'review'/(name+'_poses.png'),np.concatenate([read_png(ROOT/'review'/f) for f in posefiles],axis=1))
    (ROOT/'review'/(name+'_poses.json')).write_text(json.dumps(poses,indent=2));return {'name':name,'poses':poses,'renders':files+posefiles}

def lineup():
    bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete()
    meshes=[]
    for i,name in enumerate(NAMES):
        with bpy.data.libraries.load(str(ROOT/(name+'.blend')),link=False) as (src,dst):dst.objects=[name,name+'_Mesh']
        for o in dst.objects:bpy.context.collection.objects.link(o);o.hide_set(False);o.hide_render=False
        rig=next(o for o in dst.objects if o.type=='ARMATURE');mesh=next(o for o in dst.objects if o.type=='MESH');rig.location.x+=(i-3)*1.35;meshes.append(mesh)
    sc,cam=setup();sc.render.resolution_x=2300;sc.render.resolution_y=700;sc.cycles.samples=24
    # Ortho scale is camera width in landscape aspect, so 10.6 m gives ~3.2 m vertical span.
    shot(sc,cam,'Character_lineup.png',(0,-12,3),(0,0,.9),10.6)
    for mesh,name in zip(meshes,NAMES):tinted(mesh,name)
    shot(sc,cam,'Character_lineup_tinted.png',(0,-12,3),(0,0,.9),10.6)
    return {'lineup':NAMES}
if __name__=='__main__':
    import argparse
    p=argparse.ArgumentParser();p.add_argument('--name');p.add_argument('--poses-only',action='store_true');p.add_argument('--lineup',action='store_true');args=p.parse_args(sys.argv[sys.argv.index('--')+1:]);result=lineup() if args.lineup else run_character(args.name)
    print('@@JSON@@'+json.dumps(result));sys.stdout.flush();sys.stderr.flush();os._exit(0)
