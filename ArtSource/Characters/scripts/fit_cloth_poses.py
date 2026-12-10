"""CHAR-004 exact skin/cloth transition seams and nine-pose clearance gate.
Hidden faces are deleted first. Surviving under-edge skin points share fitted garment
vertices and their exact bone weights, so the seam cannot separate during skinning.
"""
import bpy,bmesh,json
from pathlib import Path
from mathutils.kdtree import KDTree
ROOT=Path(__file__).resolve().parents[1]
def fit(mesh,rig,settings,seam_only=False):
    from check_cloth_hair import parts,pose_ual,forehand_frames,numeric,reset
    from cloth_hair_fixes import GarmentSurface
    rig.data.pose_position='POSE';reset(rig);start=rig.location.copy();skin,cloth=parts(mesh.data)
    surface=GarmentSurface([v.co.copy() for v in mesh.data.vertices],cloth)
    ids=[i for i in skin if mesh.data.vertices[i].co.z<settings['_neck_z']+.025 and surface.covered(mesh.data.vertices[i].co)]
    flag=mesh.data.attributes.new('cloth_covered_skin','FLOAT','POINT')
    for i in ids:flag.data[i].value=1
    clothids=surface.boundary_ids;tree=KDTree(len(clothids))
    for i in clothids:tree.insert(mesh.data.vertices[i].co,i)
    tree.balance();used=set()
    for i in sorted(ids,key=lambda i:tree.find(mesh.data.vertices[i].co)[2]):
        v=mesh.data.vertices[i];j=tree.find(v.co)[1]
        cv=mesh.data.vertices[j];weights=[(g.group,g.weight) for g in cv.groups]
        for g in list(v.groups):mesh.vertex_groups[g.group].remove([i])
        for group,w in weights:mesh.vertex_groups[group].add([i],w,'REPLACE')
        v.co=cv.co
    bm=bmesh.new();bm.from_mesh(mesh.data);layer=bm.verts.layers.float['cloth_covered_skin']
    remove=[f for f in bm.faces if all(v[layer]>.5 for v in f.verts)]
    extra=len(remove);bmesh.ops.delete(bm,geom=remove,context='FACES')
    bad=[f for f in bm.faces if f.calc_area()<1e-10];extra+=len(bad);bmesh.ops.delete(bm,geom=bad,context='FACES')
    bmesh.ops.delete(bm,geom=[e for e in bm.edges if not e.link_faces],context='EDGES');bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS');bm.to_mesh(mesh.data);bm.free();mesh.data.update();bpy.context.view_layer.update()
    if seam_only:
        return {'shared_transform_seam_vertices': len(ids), 'extra_hidden_skin_faces_removed': extra}
    skin,cloth=parts(mesh.data);flag=mesh.data.attributes['cloth_covered_skin'];eligible=[i for i in skin if flag.data[i].value>.5]
    sources=json.loads((ROOT/'review/cloth_pose_sources.json').read_text());action,frames=forehand_frames(rig);poses=list(sources.items())+[(k,{'clip':'TT_Rally_Forehand','frame':f}) for k,f in frames.items()];counts={}
    for label,source in poses:
        rig.location=start;reset(rig)
        if source['clip']=='TT_Rally_Forehand':
            rig.animation_data_create();rig.animation_data.action=action
            if action.slots:rig.animation_data.action_slot=action.slots[0]
            bpy.context.scene.frame_set(source['frame']);bpy.context.view_layer.update()
        else:pose_ual(rig,source,sitting=label=='sit')
        counts[label]=numeric(mesh,cloth,eligible)['poke_through_vertices']
    reset(rig);rig.location=start;bpy.context.view_layer.update()
    if action.users<=1:bpy.data.actions.remove(action,do_unlink=True)
    result={'pose_count':len(poses),'initial_covered_transition_vertices':len(ids),'tested_transition_vertices':len(eligible),'shared_transform_seam_vertices':len(ids),'extra_hidden_skin_faces_removed':extra,'per_pose_poke':counts,'final_max_poke':max(counts.values(),default=0),'method':'retained skin rims share actual garment-opening boundary vertices and exact weights; fully hidden triangles removed'}
    (ROOT/'review'/(settings['name']+'_clearance_fit.json')).write_text(json.dumps(result,indent=2));assert result['final_max_poke']==0,result;return result
