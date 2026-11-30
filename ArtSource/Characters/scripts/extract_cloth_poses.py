"""Read the four actual game UAL1 clips and sample nine clothing stress poses."""
import bpy,json,sys,os
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete()
bpy.ops.import_scene.fbx(filepath=str(ROOT.parents[1]/'Assets/Trainoro/Art/Animations/UAL1/UAL1_Standard.fbx'))
r=next(o for o in bpy.data.objects if o.type=='ARMATURE');out={}
def sample(action,frame):
 r.animation_data_create();r.animation_data.action=action
 if action.slots:r.animation_data.action_slot=action.slots[0]
 bpy.context.scene.frame_set(frame);bpy.context.view_layer.update()
 return {'clip':action.name,'frame':frame,'bones':{b.name:{'head':list(b.head),'tail':list(b.tail),'rest':[list(row) for row in b.bone.matrix_local],'pose':[list(row) for row in b.matrix]} for b in r.pose.bones}}
for clip in ['Walk_Loop','Idle_Loop','Idle_Talking_Loop','Sitting_Idle_Loop']:
 action=next(a for a in bpy.data.actions if a.name.endswith('|'+clip));start,end=map(int,action.frame_range)
 if clip=='Walk_Loop':
  values=[]
  for f in range(start,end+1):
   sample(action,f);values.append(r.pose.bones['foot_l'].head.y-r.pose.bones['foot_r'].head.y)
  contact=start+max(range(len(values)),key=lambda i:values[i]);period=end-start
  frames=[start+(contact-start+round(phase*period))%period for phase in [0,.25,.5,.75]]
  for label,frame in zip(['walk_contact','walk_passing','walk_other_contact','walk_other_passing'],frames):out[label]=sample(action,frame)
 else:out[{'Idle_Loop':'idle','Idle_Talking_Loop':'talk','Sitting_Idle_Loop':'sit'}[clip]]=sample(action,round((start+end)/2))
(ROOT/'review/cloth_pose_sources.json').write_text(json.dumps(out,indent=2));print('@@JSON@@'+json.dumps({n:{'clip':p['clip'],'frame':p['frame']} for n,p in out.items()}));sys.stdout.flush();os._exit(0)
