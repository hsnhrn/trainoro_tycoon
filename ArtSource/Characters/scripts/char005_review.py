"""Per-outfit QA, sampled game-pose clearance, turntables and shader-colour examples.
Invoked by char005_outfits.py --stage numbers|review|verify. Uses one Blender process.
"""
import bpy,bmesh,json,sys,math,colorsys
from pathlib import Path
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from char005_outfits import ROOT,REV,HELPERS,write_png,read_png,reset,setup,shot,subset,join,skeleton,material
from cloth_hair_fixes import GarmentSurface,GarmentVolume
from check_cloth_hair import pose_ual,forehand_frames,numeric,visible_face_samples

def action_modes(rig,action):
    for layer in action.layers:
        for strip in layer.strips:
            for bag in strip.channelbags:
                for fc in bag.fcurves:
                    path=fc.data_path
                    if not path.startswith('pose.bones['):continue
                    name=path.split('"')[1]
                    if name not in rig.pose.bones:continue
                    if path.endswith('rotation_euler'):rig.pose.bones[name].rotation_mode='XYZ'
                    elif path.endswith('rotation_quaternion'):rig.pose.bones[name].rotation_mode='QUATERNION'

def poses(rig):
    sources=json.loads((ROOT/'review/cloth_pose_sources.json').read_text());action,frames=forehand_frames(rig)
    action_modes(rig,action)
    framespan=range(round(action.frame_range[0]),round(action.frame_range[1])+1);hands=[]
    for frame in framespan:
        bpy.context.scene.frame_set(frame);bpy.context.view_layer.update();hands.append(rig.pose.bones['hand_r'].head.y)
    contact=int(np.argmin(hands));back=int(np.argmax(hands[:contact+1]));frames={'forehand_backswing':list(framespan)[back],'forehand_contact':list(framespan)[contact]}
    print('Rally hand travel',max(hands)-min(hands),'frames',frames,flush=True)
    result=[('rest',('rest',None))]+[(k,('ual',v)) for k,v in sources.items()]+[(k,('action',(action,f))) for k,f in frames.items()]
    with bpy.data.libraries.load(str(ROOT.parent/'Animations/Own/ChangingAnims.blend'),link=False) as (src,dst):dst.actions=['TT_Locker_Use','TT_Bench_ChangeShoes']
    for action in dst.actions:
        end=round(action.frame_range[1]);frames=sorted(set([1,end,*range(1,end+1,10),*([51,69,101] if 'Locker' in action.name else [34,46,54,104,116,124])]))
        for f in frames:result.append((action.name+'_'+str(f),('action',(action,f))))
    return result

def apply(rig,source,start):
    rig.location=start;reset(rig)
    for b in rig.pose.bones:b.rotation_mode='QUATERNION'
    if source[0]=='rest':return
    if source[0]=='ual':pose_ual(rig,source[1],sitting=source[1]['clip'].endswith('Sitting_Idle_Loop'))
    else:
        action,frame=source[1];action_modes(rig,action);rig.animation_data_create();rig.animation_data.action=action
        if action.slots:rig.animation_data.action_slot=action.slots[0]
        bpy.context.scene.frame_set(frame);bpy.context.view_layer.update()

def tempmesh(body,cloth,reference=None,neck_reference=None):
    a=subset(body,'ClearanceBody',set(range(len(body.data.polygons))));b=subset(cloth,'ClearanceCloth',set(range(len(cloth.data.polygons))))
    a.hide_set(False);b.hide_set(False)
    n=len(a.data.vertices);skin=set()
    uv=a.data.uv_layers.active
    for f in a.data.polygons:
        p=sum((uv.data[i].uv for i in f.loop_indices),Vector((0,0)))/len(f.vertices)
        if p.x<.5 and p.y>.5:skin.update(f.vertices)
    if neck_reference is not None:skin=set(range(n))
    obj=join(a,b);obj.hide_render=True
    obj.data.calc_loop_triangles();faces=[tuple(t.vertices) for t in obj.data.loop_triangles if min(t.vertices)>=n]
    surface=GarmentSurface([v.co.copy() for v in obj.data.vertices],faces)
    if reference is not None:
        reference.data.calc_loop_triangles();surface=GarmentSurface([v.co.copy() for v in reference.data.vertices],[tuple(t.vertices) for t in reference.data.loop_triangles])
    oldsurf=None;oldvol=None;neck=0
    if neck_reference is not None:
        neck=body.parent.data.bones['neck_01'].head_local.z
        neck_reference.data.calc_loop_triangles();oldsurf=GarmentSurface([v.co.copy() for v in neck_reference.data.vertices],[tuple(t.vertices) for t in neck_reference.data.loop_triangles])
    if oldsurf:oldvol=GarmentVolume(oldsurf.coords,oldsurf.faces)
    def intended(p,margin=.012):
        if oldsurf and abs(p.x)<.14 and p.z>neck-.15:
            if not oldsurf.covered(p,margin=margin) or (oldsurf.tree.find_nearest(p)[3]>.0005 and not oldvol.contains(p)):return False
        return surface.covered(p,margin=margin)
    from char005_street_coverage import expected
    def expected_street(p):return neck_reference is not None and expected(p,body.parent,body.dimensions.z)
    eligible=[i for i in skin if (expected_street(obj.data.vertices[i].co) if neck_reference is not None else intended(obj.data.vertices[i].co))]
    volume=GarmentVolume(surface.coords,surface.faces)
    eligible=[i for i in eligible if expected_street(obj.data.vertices[i].co) or surface.tree.find_nearest(obj.data.vertices[i].co)[3]<.0005 or volume.contains(obj.data.vertices[i].co)]
    es=set(eligible);probes=[]
    for f in obj.data.polygons:
        if not all(i in skin for i in f.vertices):continue
        weights=[(1/3,1/3,1/3),(.6,.2,.2),(.2,.6,.2),(.2,.2,.6)]
        if neck_reference is not None:weights += [(.9,.05,.05),(.05,.9,.05),(.05,.05,.9),(.49,.49,.02),(.49,.02,.49),(.02,.49,.49)]
        for w in weights:
            p=sum((obj.data.vertices[i].co*v for i,v in zip(f.vertices,w)),Vector())
            if (expected_street(p) if neck_reference is not None else (intended(p,margin=.006) and (surface.tree.find_nearest(p)[3]<.0005 or volume.contains(p)))):probes.append({'polygon':f.index,'vertices':list(f.vertices),'weights':w})
    return obj,faces,eligible,probes

def visible_vertices(obj,indices,details=False,include_review=False):
    if not indices:return 0
    ev=obj.evaluated_get(bpy.context.evaluated_depsgraph_get());me=ev.to_mesh();me.calc_loop_triangles()
    coords=[v.co.copy() for v in me.vertices];tris=[tuple(t.vertices) for t in me.loop_triangles];tree=BVHTree.FromPolygons(coords,tris,all_triangles=True);count=0;visible_ids=[]
    for i in indices:
        p=coords[i]
        for d in [(0,1,-.15),(0,-1,-.5),(1,0,-.1),(-1,0,-.1)]+([(-3,5,-1.8),(0,-5,-3.8)] if include_review else []):
            ray=Vector(d).normalized();q,n,j,dist=tree.ray_cast(p-ray*8,ray)
            if j is not None and i in tris[j] and (q-p).length<.0003:count+=1;visible_ids.append(i);break
    ev.to_mesh_clear();return visible_ids if details else count

def direct_visibility(obj,indices,probes):
    """One shared BVH and one interpolation per probe; same first-hit criterion."""
    ev=obj.evaluated_get(bpy.context.evaluated_depsgraph_get());me=ev.to_mesh();me.calc_loop_triangles();world=obj.matrix_world
    coords=[world@v.co for v in me.vertices];tris=[tuple(t.vertices) for t in me.loop_triangles];tree=BVHTree.FromPolygons(coords,tris,all_triangles=True)
    localcoords=[v.co.copy() for v in me.vertices];vertextree=BVHTree.FromPolygons(localcoords,tris,all_triangles=True)
    directions={k:Vector(d).normalized() for k,d in [('front',(0,1,-.15)),('back',(0,-1,-.5)),('left',(1,0,-.1)),('right',(-1,0,-.1)),('review_front',(-3,5,-1.8)),('review_back',(0,-5,-3.8))]};visible_ids=[];counts={k:0 for k in directions};visible_probes=[]
    for i in indices:
        p=localcoords[i]
        for ray in directions.values():
            q,_,j,_=vertextree.ray_cast(p-ray*8,ray)
            if j is not None and i in tris[j] and (q-p).length<.0003:visible_ids.append(i);break
    for probe in probes:
        p=world@sum((me.vertices[i].co*w for i,w in zip(probe['vertices'],probe['weights'])),Vector());found=False
        for k,ray in directions.items():
            q,_,j,_=tree.ray_cast(p-ray*8,ray)
            if j is not None and me.loop_triangles[j].polygon_index==probe['polygon'] and (q-p).length<.001:counts[k]+=1;found=True
        if found:visible_probes.append(probe)
    ev.to_mesh_clear();return counts,visible_ids,visible_probes

def tint(name,pair):
    path=ROOT/'export'/name;arr=read_png(path/(name+'_Outfits.png')).astype(float);m=read_png(path/(name+'_OutfitsMask.png')).astype(float)/255
    rgb=arr[:,:,:3]/255
    # Exact shader HSV rule (mask colours supplied as sRGB here).
    for channel,col in enumerate(pair):
        hh,ss,vv=colorsys.rgb_to_hsv(*(np.array(col)/255));value=rgb.max(2);hsvsat=(value-rgb.min(2))/np.maximum(value,1e-8)
        newvalue=np.clip(value*(.55+vv*.6),0,1);sat=hsvsat*.15+ss*.85
        unit=np.array(colorsys.hsv_to_rgb(hh,1,1));newrgb=newvalue[:,:,None]*(1-sat[:,:,None]+sat[:,:,None]*unit)
        rgb=rgb*(1-m[:,:,channel,None])+newrgb*m[:,:,channel,None]
    arr[:,:,:3]=rgb*255;out=REV/(name+'_tint_'+str(pair[0][0])+'.png');write_png(out,np.uint8(np.clip(arr,0,255)));return out

def unshadowed_preview(name,path):
    """Review-only diffuse + ambient approximation of Trainoro/Character (KI-049).
    It uses geometric normals and the real atlas; no received ray-traced shadows.
    """
    mat=material(name,path);tree=mat.node_tree;nodes=tree.nodes;texture=next(n for n in nodes if n.type=='TEX_IMAGE');geo=nodes.new('ShaderNodeNewGeometry')
    flip=nodes.new('ShaderNodeMath');flip.operation='MULTIPLY_ADD';flip.inputs[1].default_value=-2;flip.inputs[2].default_value=1;tree.links.new(geo.outputs['Backfacing'],flip.inputs[0])
    normal=nodes.new('ShaderNodeVectorMath');normal.operation='SCALE';tree.links.new(geo.outputs['Normal'],normal.inputs[0]);tree.links.new(flip.outputs[0],normal.inputs['Scale'])
    dot=nodes.new('ShaderNodeVectorMath');dot.operation='DOT_PRODUCT';dot.inputs[1].default_value=Vector((-.4,-.6,.7)).normalized();tree.links.new(normal.outputs[0],dot.inputs[0])
    clamp=nodes.new('ShaderNodeMath');clamp.operation='MAXIMUM';clamp.inputs[1].default_value=0;tree.links.new(dot.outputs['Value'],clamp.inputs[0])
    shade=nodes.new('ShaderNodeMath');shade.operation='MULTIPLY_ADD';shade.inputs[1].default_value=.55;shade.inputs[2].default_value=.45;tree.links.new(clamp.outputs[0],shade.inputs[0])
    color=nodes.new('ShaderNodeVectorMath');color.operation='SCALE';tree.links.new(texture.outputs['Color'],color.inputs[0]);tree.links.new(shade.outputs[0],color.inputs['Scale'])
    em=nodes.new('ShaderNodeEmission');tree.links.new(color.outputs[0],em.inputs['Color']);transparent=nodes.new('ShaderNodeBsdfTransparent');cutoff=nodes.new('ShaderNodeMath');cutoff.operation='GREATER_THAN';cutoff.inputs[1].default_value=.5;tree.links.new(texture.outputs['Alpha'],cutoff.inputs[0]);mix=nodes.new('ShaderNodeMixShader');tree.links.new(cutoff.outputs[0],mix.inputs[0]);tree.links.new(transparent.outputs[0],mix.inputs[1]);tree.links.new(em.outputs[0],mix.inputs[2]);tree.links.new(mix.outputs[0],nodes.get('Material Output').inputs['Surface']);return mat

def render(name,rig,body,outfits,metadata,start,only=None):
    sc,cam=setup();sc.render.resolution_x=320;sc.render.resolution_y=440;sc.cycles.samples=12;sc.cycles.use_denoising=True;sc.render.threads=2
    # Trainoro/Character does not receive shadows (KI-049). Match that in reviews.
    for obj in [body,*outfits]:obj.visible_shadow=False
    height=body.dimensions.z;original=outfits[0].data.materials[0];body_original=body.data.materials[0]
    street_preview=unshadowed_preview('Street unshadowed review',ROOT/'export'/name/(name+'_Outfits.png'))
    if only=='Street':body.data.materials[0]=unshadowed_preview('Body unshadowed review',ROOT/'export'/name/(name+'_Atlas.png'))
    pairs=[((25,48,90),(240,243,246)),((246,202,26),(24,27,34)),((27,151,154),(235,112,38))]
    tinted=[material('Review '+str(i),tint(name,p)) for i,p in enumerate(pairs)]
    default=tinted[0]
    selected={}
    for label,source in metadata:
        if label=='idle':selected['idle']=(label,source)
        elif label=='walk_contact':selected['walk']=(label,source)
        elif label=='sit':selected['sit']=(label,source)
        elif label=='forehand_contact':selected['rally']=(label,source)
        elif label=='TT_Locker_Use_51':selected['locker']=(label,source)
        elif label=='TT_Bench_ChangeShoes_46':selected['shoe_tying']=(label,source)
    for k,outfit in enumerate(outfits):
        if only is not None and not outfit.name.endswith('_'+only):continue
        for o in outfits:o.hide_render=o!=outfit;o.hide_set(o!=outfit)
        outfit.data.materials[0]=street_preview if k==0 else default
        rig.location=start;reset(rig);row=[]
        for view,pos in [('front',(0,-5,height*.52)),('side',(5,0,height*.52)),('back',(0,5,height*.52))]:
            file='char005/'+outfit.name+'_'+view+'.png';shot(sc,cam,file,pos,(0,0,height*.49),height*1.14);row.append(read_png(ROOT/'review'/file))
        write_png(REV/(outfit.name+'_turntable.png'),np.concatenate(row,1))
        rows=[]
        for label,(actual,source) in selected.items():
            apply(rig,source,start);coords=[body.matrix_world@v.co for v in body.evaluated_get(bpy.context.evaluated_depsgraph_get()).data.vertices]
            lo=np.array([p[:] for p in coords]).min(0);hi=np.array([p[:] for p in coords]).max(0);target=Vector((lo+hi)/2);target.z=max(target.z,.6);scale=height*1.17
            views=[]
            for view,offset in [('front',(3,-5,1.8)),('back',(0,5,3.8))]:
                file='char005/'+outfit.name+'_'+label+'_'+view+'.png';shot(sc,cam,file,target+Vector(offset),target,scale);views.append(read_png(ROOT/'review'/file))
            rows.append(np.concatenate(views,1))
        write_png(REV/(outfit.name+'_poses.png'),np.concatenate(rows,0))
        outfit.data.materials[0]=original
    rig.location=start;reset(rig);rows=[]
    for k,outfit in enumerate(outfits[1:]):
        if only not in [None,'Colours']:continue
        for o in outfits:o.hide_render=o!=outfit;o.hide_set(o!=outfit)
        row=[]
        for i,m in enumerate(tinted):
            outfit.data.materials[0]=m;file='char005/'+outfit.name+'_colour_'+str(i)+'.png';shot(sc,cam,file,(2,-5,height*.65),(0,0,height*.49),height*1.14);row.append(read_png(ROOT/'review'/file))
        rows.append(np.concatenate(row,1));outfit.data.materials[0]=original
    if rows:write_png(REV/(name+'_sport_colours.png'),np.concatenate(rows,0))
    body.data.materials[0]=body_original
    return list(selected)

def verify(name):
    # Compare actual FBX round trips rather than only the source armature.
    bpy.ops.wm.read_homefile(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(ROOT/'work/char005_inputs'/(name+'.fbx')))
    r=next(o for o in bpy.data.objects if o.type=='ARMATURE');before=skeleton(r)
    bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete();bpy.data.orphans_purge(do_recursive=True)
    bpy.ops.import_scene.fbx(filepath=str(ROOT/'export'/name/(name+'.fbx')))
    rigs=[o for o in bpy.data.objects if o.type=='ARMATURE'];meshes=[o for o in bpy.data.objects if o.type=='MESH'];after=skeleton(rigs[0]);diff=[k for k in set(before)|set(after) if before.get(k)!=after.get(k) or k not in before or k not in after]
    rec={'armatures':len(rigs),'meshes':{o.name:len(o.data.polygons) for o in meshes},'bone_count':len(after),'bone_differences':diff,'materials':len({m for o in meshes for m in o.data.materials}),'max_weights':max(len(v.groups) for o in meshes for v in o.data.vertices),'textures':{suffix:list(read_png(ROOT/'export'/name/(name+suffix+'.png')).shape) for suffix in ['_Atlas','_Outfits','_OutfitsMask']}}
    assert len(rigs)==1 and len(meshes)==5 and not diff and rec['materials']==2 and rec['max_weights']<=4,rec
    (REV/(name+'_fbx.json')).write_text(json.dumps(rec,indent=2));return rec

def run(name,stage):
    if stage=='verify':return verify(name)
    bpy.ops.wm.open_mainfile(filepath=str(ROOT/(name+'.blend')))
    rig=bpy.data.objects[name];body=bpy.data.objects[name+'_Body'];outfits=[bpy.data.objects[name+'_Outfit_'+s] for s in ['Street','Sport1','Sport2','Sport3']];reset(rig);start=rig.location.copy()
    metadata=poses(rig);rig.location=start;reset(rig)
    if stage.startswith('render'):return {'renders':render(name,rig,body,outfits,metadata,start,stage[6:] or None)}
    sys.path.insert(0,str(HELPERS/'blender-asset-qa/scripts'));import qa_check
    report={'name':name,'pose_samples':len(metadata),'method':{'coverage':'retained skin inside/touching the garment union in rest pose, within 90 mm of surface and 12 mm from actual openings; exposed rest skin excluded','face_probes':'Street direct visibility: ten barycentric probes including edges/corners; diagnostic volume counts and sports checks: original four probes','outside_tolerance_m':.0005,'visibility':'first-hit rays from front, back and both sides; Street also uses the exact front-oblique and back/above review-camera directions','street_limb_coverage':'direct first-hit visibility across all retained body geometry in fixed trouser/torso/long-sleeve coverage, independent of UV quadrant or capped volume containment','street_openings':'fixed bind-pose coverage excludes the open neckline, hands beyond the cuff and feet below the ankle boundary; all body UV regions are included','own_clips':'existing ANIM-001 actions at 10-frame intervals plus task peaks'},'outfits':{}}
    cached=None
    for outfit in outfits:
        print('Checking '+outfit.name,flush=True)
        for o in outfits:o.hide_set(o!=outfit);o.hide_render=o!=outfit
        reset(rig);rig.location=start
        qa=qa_check.run(objects=[body.name,outfit.name],profile='game')
        tmp,faces,eligible,probes=tempmesh(body,outfit,neck_reference=outfits[1] if outfit==outfits[0] else None);per={}
        if outfit==outfits[1]:cached=(eligible,probes)
        elif outfit==outfits[2]:eligible,probes=cached
        rawprobes=[p for p in probes if tuple(p['weights']) in [(1/3,1/3,1/3),(.6,.2,.2),(.2,.6,.2),(.2,.2,.6)]] if outfit==outfits[0] else probes
        for label,source in metadata:
            apply(rig,source,start);n=numeric(tmp,faces,eligible,rawprobes)
            if outfit==outfits[0]:
                visible,ids,hits=direct_visibility(tmp,eligible,probes);vertices=len(ids)
                if label=='rest':
                    original={v:visible_face_samples(tmp,probes,Vector(d).normalized()) for v,d in [('front',(0,1,-.15)),('back',(0,-1,-.5)),('left',(1,0,-.1)),('right',(-1,0,-.1)),('review_front',(-3,5,-1.8)),('review_back',(0,-5,-3.8))]}
                    assert visible==original and vertices==visible_vertices(tmp,eligible,include_review=True),('Visibility acceleration changed the check',visible,original,vertices,visible_vertices(tmp,eligible,include_review=True))
                if vertices:n['visibility_candidate_indices']=ids
                if hits:n['visibility_candidate_faces']=hits
            else:
                visible={v:visible_face_samples(tmp,n['outside_face_samples'],Vector(d).normalized()) for v,d in [('front',(0,1,-.15)),('back',(0,-1,-.5)),('left',(1,0,-.1)),('right',(-1,0,-.1))]}
                vertices=visible_vertices(tmp,n['outside_vertex_indices'])
            per[label]={**n,'visible_face_samples':visible,'visible_vertex_samples':vertices}
        bpy.data.objects.remove(tmp,do_unlink=True);reset(rig);rig.location=start
        report['outfits'][outfit.name]={'qa':qa,'eligible_skin_vertices':len(eligible),'face_probes':len(probes),'poses':per,'max_poke_vertices':max(n['poke_through_vertices'] for n in per.values()),'max_visible_vertex_samples':max(n['visible_vertex_samples'] for n in per.values()),'max_visible_face_samples':max(max(n['visible_face_samples'].values()) for n in per.values())}
        (REV/(name+'_checks.json')).write_text(json.dumps(report,indent=2))
        print(outfit.name,qa['pass'],report['outfits'][outfit.name]['max_poke_vertices'],report['outfits'][outfit.name]['max_visible_face_samples'],flush=True)
    if stage=='review':report['rendered_poses']=render(name,rig,body,outfits,metadata,start)
    (REV/(name+'_checks.json')).write_text(json.dumps(report,indent=2));return {'name':name,'checked_outfits':4}
