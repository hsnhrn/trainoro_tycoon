import bpy,json,sys,os
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete()
bpy.ops.import_scene.fbx(filepath=str(ROOT.parents[1]/'Assets/Trainoro/Art/Animations/UAL1/UAL1_Standard.fbx'))
rig=next(o for o in bpy.data.objects if o.type=='ARMATURE')
result={'rig':rig.name,'bones':[(b.name,list(b.head_local),list(b.tail_local)) for b in rig.data.bones],'actions':[(a.name,list(a.frame_range)) for a in bpy.data.actions]}
print('@@JSON@@'+json.dumps(result));sys.stdout.flush();os._exit(0)
