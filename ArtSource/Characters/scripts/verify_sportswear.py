"""Round-trip all seven FBXs and check image formats, tint isolation, weights and rig hierarchy."""
import bpy,sys,os,json
import numpy as np,OpenImageIO as oiio
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
NAMES=['Member_A_v2','Member_B','Member_C','Member_D','Member_E','Coach_A','Coach_B']
def imageinfo(p):
    f=oiio.ImageInput.open(str(p));s=f.spec();a=np.asarray(f.read_image(format=oiio.UINT8));r={'width':s.width,'height':s.height,'channels':s.nchannels,'bytes':p.stat().st_size};f.close();return r,a
with bpy.data.libraries.load(str(ROOT/'Member_A.blend'),link=False) as (s,d):d.objects=['Member_A']
reference={b.name:b.parent.name if b.parent else None for b in d.objects[0].data.bones}
report={}
for name in NAMES:
    bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete()
    folder=ROOT/'export'/name;bpy.ops.import_scene.fbx(filepath=str(folder/(name+'.fbx')))
    rigs=[o for o in bpy.context.scene.objects if o.type=='ARMATURE'];meshes=[o for o in bpy.context.scene.objects if o.type=='MESH'];assert len(rigs)==len(meshes)==1
    rig,mesh=rigs[0],meshes[0];mesh.data.calc_loop_triangles();metrics=json.loads((ROOT/'review'/(name+'_build.json')).read_text())
    boneparents={b.name:b.parent.name if b.parent else None for b in rig.data.bones};assert boneparents==reference
    actual=len(mesh.data.loop_triangles);assert actual==metrics['total'] and actual<=10000
    assert len(mesh.material_slots)==1 and mesh.data.shape_keys is None
    weights=[[g.weight for g in v.groups if g.weight>1e-7] for v in mesh.data.vertices];maxw=max(map(len,weights));err=max(abs(sum(w)-1) for w in weights);assert maxw<=4 and err<1e-5 and all(weights)
    atlas,rgba=imageinfo(folder/(name+'_Atlas.png'));mask,gray=imageinfo(folder/(name+'_ClothMask.png'));assert (atlas['width'],atlas['height'],atlas['channels'])==(1024,1024,4);assert(mask['width'],mask['height'],mask['channels'])==(1024,1024,1)
    gray=gray.reshape(1024,1024);outside=gray.copy();outside[:512,512:]=0;assert not outside.any()
    bounds=[mesh.matrix_world@v.co for v in mesh.data.vertices];zmin=min(p.z for p in bounds);height=max(p.z for p in bounds)-zmin;assert abs(zmin)<.0001
    report[name]={'roundtrip_pass':True,'triangles':actual,'materials':len(mesh.material_slots),'bones':len(boneparents),'bone_hierarchy_matches_reference':True,'max_weights':maxw,'weight_sum_max_error':err,'ground_z':zmin,'height_m':height,'mesh_scale':list(mesh.scale),'rig_scale':list(rig.scale),'atlas':atlas,'mask':mask,'mask_nonblack_pixels':int(np.count_nonzero(gray)),'mask_pixels_outside_tinted_quarter':int(np.count_nonzero(outside)),'fbx_bytes':(folder/(name+'.fbx')).stat().st_size,'blend_bytes':(ROOT/(name+'.blend')).stat().st_size}
(ROOT/'review/sportswear_verification.json').write_text(json.dumps(report,indent=2));print('@@JSON@@'+json.dumps(report));sys.stdout.flush();os._exit(0)
