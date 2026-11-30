"""CHAR-004: actual game-pose reviews from behind/above and behind; numeric covered-skin checks.
Run via run_in_blender.py --user-prefs --blend <Name>.blend ... -- --name <Name> [--numbers-only].
--heads appends all seven neutral exports and renders paired top/game-view head sheets.
"""
import bpy,sys,os,json,math
from pathlib import Path
import numpy as np
from mathutils import Vector,Matrix
ROOT=Path(__file__).resolve().parents[1];sys.path.insert(0,str(Path(__file__).resolve().parent))
from cloth_hair_fixes import GarmentSurface,GarmentVolume
from render_sportswear import setup,shot,read_png,tinted,reset
from build_character import write_png
NAMES=['Member_A_v2','Member_B','Member_C','Member_D','Member_E','Coach_A','Coach_B']

def parts(mesh):
    mesh.calc_loop_triangles();uv=mesh.uv_layers['Atlas'];skin=set();cloth=[]
    for t in mesh.loop_triangles:
        p=sum((uv.data[i].uv for i in t.loops),Vector((0,0)))/3
        if p.x<.5 and p.y>.5:skin.update(t.vertices)
        elif p.x>.5 and (p.y>.5 or p.y<.25):cloth.append(tuple(t.vertices))
    return skin,cloth

def pose_ual(rig,source,sitting=False):
    reset(rig)
    for b in rig.pose.bones:
        if b.name=='Root':continue
        key={'head':'Head'}.get(b.name,b.name)
        if key not in source['bones']:continue
        src=source['bones'][key];rest=b.bone.matrix_local;pos=rest.translation.copy()
        if b.parent:pos=b.parent.matrix@b.parent.bone.matrix_local.inverted()@pos
        direction=(Vector(src['tail'])-Vector(src['head'])).normalized()
        if sitting and b.name.startswith('thigh_'):
            side=b.name[-1];calf=rig.data.bones['calf_'+side];cs=source['bones']['calf_'+side];cd=(Vector(cs['tail'])-Vector(cs['head'])).normalized()
            height=rig.data.bones['foot_'+side].head_local.z+calf.length*abs(cd.z);hip=.48+pos.z-rig.pose.bones['pelvis'].head.z;dz=max(-.6,min(.6,(height-hip)/b.bone.length));factor=math.sqrt(1-dz*dz)/max(math.hypot(direction.x,direction.y),1e-6);direction=Vector((direction.x*factor,direction.y*factor,dz))
        restdir=(b.bone.tail_local-b.bone.head_local).normalized()
        # Preserve the game's axial twist as well as its bone direction; adapt A/T rest-pose differences.
        sr=Matrix(src['rest']).to_quaternion();sp=Matrix(src['pose']).to_quaternion()
        source_rest_dir=sr@Vector((0,1,0));source_pose_dir=(Vector(src['tail'])-Vector(src['head'])).normalized()
        swing=source_rest_dir.rotation_difference(source_pose_dir);twist=(sp@sr.inverted())@swing.inverted()
        transport=source_pose_dir.rotation_difference(direction);twist=transport@twist@transport.inverted()
        rot=twist@restdir.rotation_difference(direction)@rest.to_quaternion()
        m=rot.to_matrix().to_4x4();m.translation=pos;b.matrix=m;bpy.context.view_layer.update()
    if sitting:
        rig.location.y+=.33;rig.location.z+=.48-(rig.matrix_world@rig.pose.bones['pelvis'].head).z;bpy.context.view_layer.update()

def forehand_frames(rig):
    reset(rig)
    with bpy.data.libraries.load(str(ROOT/'Member_A.blend'),link=False) as (src,dst):dst.actions=['TT_Rally_Forehand']
    a=dst.actions[0];rig.animation_data_create();rig.animation_data.action=a
    if a.slots:rig.animation_data.action_slot=a.slots[0]
    positions={s:[] for s in ['l','r']};frames=range(int(a.frame_range[0]),int(a.frame_range[1])+1)
    for f in frames:
        bpy.context.scene.frame_set(f);bpy.context.view_layer.update()
        for side in positions:positions[side].append(rig.pose.bones['hand_'+side].head.y)
    side=max(positions,key=lambda s:max(positions[s])-min(positions[s]));vals=positions[side];contact=min(range(len(vals)),key=lambda i:vals[i]);back=max(range(contact+1),key=lambda i:vals[i]);return a,{'forehand_backswing':list(frames)[back],'forehand_contact':list(frames)[contact]}

def numeric(mesh,cloth,eligible,face_probes=None):
    dg=bpy.context.evaluated_depsgraph_get();ev=mesh.evaluated_get(dg);me=ev.to_mesh();surface=GarmentSurface([v.co.copy() for v in me.vertices],cloth);outside=[];maxsigned=0.;rayrescued=0
    volume=GarmentVolume([v.co.copy() for v in me.vertices],cloth)
    for i in eligible:
        v=me.vertices[i];q,n,_,d=surface.tree.find_nearest(v.co);signed=(v.co-q).dot(n)
        if d<=.0005 or volume.contains(v.co):continue
        outside.append(i);maxsigned=max(maxsigned,d)
    face_outside=[]
    for probe in face_probes or []:
        point=sum((me.vertices[i].co*w for i,w in zip(probe['vertices'],probe['weights'])),Vector())
        if surface.covered(point,margin=.006) and surface.tree.find_nearest(point)[3]>.0005 and not volume.contains(point):face_outside.append(probe)
    ev.to_mesh_clear();return {'covered_face_samples_tested':len(face_probes or []),'face_interior_outside_samples':len(face_outside),'outside_face_samples':face_outside,'covered_skin_vertices_tested':len(eligible),'poke_through_vertices':len(outside),'outside_vertex_indices':outside,'max_outside_distance_m':maxsigned,'inner_layer_vertices_occluded_by_outer':rayrescued}

def visible_face_samples(mesh,probes,view_direction):
    from mathutils.bvhtree import BVHTree
    if not probes:return 0
    ev=mesh.evaluated_get(bpy.context.evaluated_depsgraph_get());me=ev.to_mesh();me.calc_loop_triangles();world=mesh.matrix_world
    tree=BVHTree.FromPolygons([world@v.co for v in me.vertices],[tuple(t.vertices) for t in me.loop_triangles],all_triangles=True);count=0
    for probe in probes:
        point=world@sum((me.vertices[i].co*w for i,w in zip(probe['vertices'],probe['weights'])),Vector())
        hit,n,index,d=tree.ray_cast(point-view_direction*8,view_direction)
        if index is not None and me.loop_triangles[index].polygon_index==probe['polygon'] and (hit-point).length<.001:count+=1
    ev.to_mesh_clear();return count

def character(name,numbers_only=False):
    rig=bpy.data.objects[name];mesh=bpy.data.objects[name+'_Mesh']
    # Review the deliverable only; discard live MPFB sources and unused high-resolution bake inputs.
    for ob in list(bpy.data.objects):
        if ob not in [rig,mesh]:bpy.data.objects.remove(ob,do_unlink=True)
    bpy.data.orphans_purge(do_recursive=True)
    reset(rig);start=rig.location.copy();h=mesh.dimensions.z
    for o in bpy.context.scene.objects:
        if o.type in ('MESH','ARMATURE'):o.hide_render=o not in [rig,mesh]
    skin,cloth=parts(mesh.data);surface=GarmentSurface([v.co.copy() for v in mesh.data.vertices],cloth);neck=rig.data.bones['neck_01'].head_local.z
    coverage=mesh.data.attributes.get('cloth_covered_skin')
    eligible=[i for i in skin if coverage.data[i].value>.5] if coverage else [i for i in skin if mesh.data.vertices[i].co.z<neck+.025 and surface.covered(mesh.data.vertices[i].co)]
    face_probes=[];volume=GarmentVolume(surface.coords,cloth);eligible_set=set(eligible)
    for face in mesh.data.polygons:
        if not all(i in skin for i in face.vertices) or not any(i in eligible_set for i in face.vertices):continue
        for weights in [(1/3,1/3,1/3),(.6,.2,.2),(.2,.6,.2),(.2,.2,.6)]:
            point=sum((mesh.data.vertices[i].co*w for i,w in zip(face.vertices,weights)),Vector())
            if surface.covered(point,margin=.006) and (surface.tree.find_nearest(point)[3]<=.0005 or volume.contains(point)):
                face_probes.append({'polygon':face.index,'vertices':list(face.vertices),'weights':weights})
    sources=json.loads((ROOT/'review/cloth_pose_sources.json').read_text());action,frames=forehand_frames(rig)
    metadata=[(k,v) for k,v in sources.items()]+[(label,{'clip':'TT_Rally_Forehand','frame':f}) for label,f in frames.items()]
    sc,cam=setup();sc.render.resolution_x=448;sc.render.resolution_y=560;sc.cycles.samples=8
    if not numbers_only:tinted(mesh,name)
    report={'name':name,'method':{'rest_coverage_opening_margin_m':.012,'rest_max_surface_distance_m':.09,'outside_tolerance_m':.0005,'face_interior_check':'potential exits checked for actual visibility using a first-hit surface ray from each requested camera','test':'posed covered-skin vertices against union of fitted garment components, capped openings for numeric test only; majority of three parity rays','excluded':'exposed skin and 12 mm band at actual garment boundaries'},'poses':{},'views':['behind_above_40deg','behind_shoulder_height'],'order':[k for k,v in metadata]};rows=[[],[]]
    for label,p in metadata:
        rig.location=start;reset(rig)
        if p['clip']=='TT_Rally_Forehand':
            rig.animation_data_create();rig.animation_data.action=action
            if action.slots:rig.animation_data.action_slot=action.slots[0]
            sc.frame_set(p['frame']);bpy.context.view_layer.update()
        else:pose_ual(rig,p,sitting=label=='sit')
        report['poses'][label]={'clip':p['clip'],'frame':p['frame'],**numeric(mesh,cloth,eligible,face_probes)}
        target=(0,rig.location.y,h*.50 if label!='sit' else .72)
        for row,(view,pos) in enumerate([('game',(0,4+rig.location.y,target[2]+3.36)),('back',(0,5+rig.location.y,h*.78))]):
            direction=(Vector(target)-Vector(pos)).normalized()
            report['poses'][label]['visible_face_poke_samples_'+view]=visible_face_samples(mesh,report['poses'][label]['outside_face_samples'],direction)
            if numbers_only:continue
            file=name+'_'+label+'_'+view+'.png';shot(sc,cam,file,pos,target,h*1.17);rows[row].append(read_png(ROOT/'review'/file))
    if not numbers_only:write_png(ROOT/'review'/(name+'_cloth_check.png'),np.concatenate([np.concatenate(row,axis=1) for row in rows],axis=0))
    report['max_visible_face_poke_samples']=max(max(p['visible_face_poke_samples_game'],p['visible_face_poke_samples_back']) for p in report['poses'].values());report['max_face_interior_outside_samples']=max(p['face_interior_outside_samples'] for p in report['poses'].values());report['max_poke_through_vertices']=max(p['poke_through_vertices'] for p in report['poses'].values());report['tested_skin_vertices']=len(skin);report['covered_skin_vertices']=len(eligible)
    suffix='_poke_check.json' if numbers_only else '_cloth_check.json';(ROOT/'review'/(name+suffix)).write_text(json.dumps(report,indent=2));return {name:report['max_poke_through_vertices'],'covered_vertices_tested':len(eligible)}

def heads():
    bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete();pairs=[[],[]]
    for name in NAMES:
        with bpy.data.libraries.load(str(ROOT/(name+'.blend')),link=False) as (src,dst):dst.objects=[name,name+'_Mesh']
        for o in dst.objects:bpy.context.collection.objects.link(o);o.hide_set(False);o.hide_render=False
        rig=next(o for o in dst.objects if o.type=='ARMATURE');mesh=next(o for o in dst.objects if o.type=='MESH');reset(rig)
        for o in bpy.context.scene.objects:
            if o.type=='MESH':o.hide_render=o!=mesh
        for ob in list(bpy.context.scene.objects):
            if ob.type in ('LIGHT','CAMERA'):bpy.data.objects.remove(ob,do_unlink=True)
        sc,cam=setup();sc.render.resolution_x=sc.render.resolution_y=512;sc.cycles.samples=16
        head=rig.matrix_world@rig.pose.bones['head'].head;head.z=mesh.dimensions.z-.10
        for row,(label,offset) in enumerate([('top',(0,0,4)),('game',(0,4,3.36))]):
            file=name+'_head_'+label+'.png';shot(sc,cam,file,head+Vector(offset),head,.43);pairs[row].append(read_png(ROOT/'review'/file))
    write_png(ROOT/'review/Heads_from_above.png',np.concatenate([np.concatenate(row,axis=1) for row in pairs],axis=0));return {'heads':NAMES}
if __name__=='__main__':
    try:
        import argparse
        p=argparse.ArgumentParser();p.add_argument('--name');p.add_argument('--numbers-only',action='store_true');p.add_argument('--heads',action='store_true');a=p.parse_args(sys.argv[sys.argv.index('--')+1:]);result=heads() if a.heads else character(a.name,a.numbers_only);print('@@JSON@@'+json.dumps(result));sys.stdout.flush();os._exit(0)
    except Exception:
        import traceback
        traceback.print_exc();sys.stdout.flush();sys.stderr.flush();os._exit(1)
