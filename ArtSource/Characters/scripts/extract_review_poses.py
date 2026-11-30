"""Read the actual game's UAL1 sitting clip for review retargeting. No source asset writes."""
import bpy,json,sys,os
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete()
bpy.ops.import_scene.fbx(filepath=str(ROOT.parents[1]/'Assets/Trainoro/Art/Animations/UAL1/UAL1_Standard.fbx'))
r=next(o for o in bpy.data.objects if o.type=='ARMATURE');a=next(a for a in bpy.data.actions if a.name.endswith('Sitting_Idle_Loop'));r.animation_data_create();r.animation_data.action=a
if a.slots:r.animation_data.action_slot=a.slots[0]
bpy.context.scene.frame_set(25);bpy.context.view_layer.update()
data={'source':'Assets/Trainoro/Art/Animations/UAL1/UAL1_Standard.fbx','action':a.name,'frame':25,'bones':{b.name:{'rest':[list(row) for row in b.bone.matrix_local],'pose':[list(row) for row in b.matrix],'head':list(b.head),'tail':list(b.tail)} for b in r.pose.bones}}
(ROOT/'review/sitting_pose_source.json').write_text(json.dumps(data,indent=2));print('@@JSON@@'+json.dumps({'action':a.name,'pelvis':list(r.pose.bones['pelvis'].head),'thigh':list(r.pose.bones['thigh_l'].tail)}));sys.stdout.flush();os._exit(0)
