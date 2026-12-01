"""ANIM-001. Run Blender -b -t 2 --python-exit-code 1 -P this_file.
Original hand-authored task-space keys, analytic two-link limb solves, baked FK.
No external solver or generators. Rebuilds only this handoff's own outputs.
"""
import bpy, json, math, sys, os, argparse, hashlib, subprocess
import numpy as np
from pathlib import Path
from mathutils import Vector, Matrix, Quaternion
ROOT=Path(__file__).resolve().parents[4]
OUT=ROOT/'ArtSource/Animations/Own'
P=argparse.ArgumentParser();P.add_argument('--render',action='store_true');P.add_argument('--verify',action='store_true')
args=P.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
for d in ['review','export']: (OUT/d).mkdir(parents=True,exist_ok=True)
# Time (seconds), lean (degrees), hand wrist targets (x, forward=-Y, z).
SPEC={
'TT_Locker_Use':{'seconds':5,'keys':[
(0,0,(-.18,-.16,.94),(.18,-.16,.94)),
(.6,2,(-.12,-.32,1.10),(.18,-.16,.94)),
(1.2,2,(-.28,-.20,1.10),(.18,-.19,1.00)),
(2,3,(-.10,-.31,1.37),(.16,-.28,1.30)),
(2.7,3,(-.08,-.29,1.34),(.13,-.30,1.34)),
(3.3,1,(-.13,-.19,1.05),(.18,-.17,.98)),
(4.1,2,(-.28,-.20,1.10),(.18,-.16,.94)),
(4.55,1,(-.12,-.32,1.10),(.18,-.16,.94)),
(5,0,(-.18,-.16,.94),(.18,-.16,.94))]},
'TT_Bench_ChangeShoes':{'seconds':7,'hip_y':-.16,'foot_y':-.30,'pelvis_tilt':20,'tilt_fade_degrees':200,'keys':[
(0,0,(-.16,-.26,.66),(.16,-.26,.66)),
(.5,8,(-.13,-.26,.66),(.14,-.26,.66)),
(1.3,102,(.10,-.26,.22),(.21,-.26,.22)),
(1.55,102,(.09,-.25,.22),(.22,-.27,.22)),
(1.8,102,(.13,-.28,.22),(.19,-.24,.22)),
(2.05,102,(.09,-.25,.22),(.22,-.27,.22)),
(2.3,102,(.13,-.28,.22),(.19,-.24,.22)),
(2.9,5,(-.16,-.26,.66),(.16,-.26,.66)),
(3.4,8,(-.14,-.26,.66),(.13,-.26,.66)),
(4.1,102,(-.21,-.26,.22),(-.10,-.26,.22)),
(4.35,102,(-.22,-.27,.22),(-.09,-.25,.22)),
(4.6,102,(-.19,-.24,.22),(-.13,-.28,.22)),
(4.85,102,(-.22,-.27,.22),(-.09,-.25,.22)),
(5.1,102,(-.19,-.24,.22),(-.13,-.28,.22)),
(5.8,0,(-.16,-.26,.66),(.16,-.26,.66)),
(6.4,0,(-.16,-.26,.66),(.16,-.26,.66)),
(7,0,(-.16,-.26,.66),(.16,-.26,.66))]}}

def clean():
    bpy.ops.wm.read_homefile(use_empty=True)

def load_member():
    clean()
    with bpy.data.libraries.load(str(ROOT/'ArtSource/Characters/Member_A.blend'),link=False) as (src,dst):
        dst.objects=['Member_A','Member_A_Mesh']
    for ob in dst.objects:bpy.context.collection.objects.link(ob)
    r=bpy.data.objects['Member_A'];m=bpy.data.objects['Member_A_Mesh']
    r.animation_data_clear();r.location=(0,0,0);r.rotation_euler=(0,0,0);r.scale=(1,1,1)
    for a in list(bpy.data.actions):bpy.data.actions.remove(a)
    for b in r.pose.bones:b.matrix_basis=Matrix.Identity(4);b.rotation_mode='QUATERNION'
    bpy.context.view_layer.update()
    return r,m

def reference():
    clean()
    bpy.ops.import_scene.fbx(filepath=str(ROOT/'ArtSource/Animations/UAL1/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx'))
    r=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
    a=next(a for a in bpy.data.actions if a.name.endswith('Sitting_Idle_Loop'))
    r.animation_data.action=a
    if a.slots:r.animation_data.action_slot=a.slots[0]
    bpy.context.scene.frame_set(int(a.frame_range[0]));bpy.context.view_layer.update()
    # UAL faces opposite Member_A. Normalize heading 180 degrees, keep metres.
    turn=Matrix.Rotation(math.pi,4,'Z');world=turn@r.matrix_world
    data={'file':'ArtSource/Animations/UAL1/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx','action':a.name,'frame':int(a.frame_range[0]),'pelvis_z':(world@r.pose.bones['pelvis'].head).z,
          'thigh_angle_degrees':math.degrees(math.asin((r.pose.bones['thigh_l'].tail-r.pose.bones['thigh_l'].head).normalized().z)),
          'bones':{b.name:{'head':list(world@b.head),'tail':list(world@b.tail)} for b in r.pose.bones}}
    return data

def rotbone(r,name,delta):
    b=r.pose.bones[name];rest=b.bone.matrix_local
    pos=rest.translation.copy()
    if b.parent:pos=b.parent.matrix@b.parent.bone.matrix_local.inverted()@pos
    mat=(delta@rest.to_quaternion()).to_matrix().to_4x4();mat.translation=pos;b.matrix=mat
    bpy.context.view_layer.update()

def aim(r,name,direction):
    b=r.pose.bones[name];rest=b.bone
    d=(rest.tail_local-rest.head_local).normalized()
    rotbone(r,name,d.rotation_difference(Vector(direction).normalized()))

def solve(r,upper,lower,target,pole):
    a=r.pose.bones[upper];b=r.pose.bones[lower]
    start=a.head.copy();target=Vector(target);v=target-start;d=v.length;u=v.normalized()
    l1=a.bone.length;l2=b.bone.length
    # No stretch: task-space targets must be anatomically reachable.
    d=min(l1+l2-.00001,max(abs(l1-l2)+.00001,d));end=start+u*d
    along=(l1*l1-l2*l2+d*d)/(2*d);h=math.sqrt(max(0,l1*l1-along*along))
    p=Vector(pole);p=(p-u*p.dot(u)).normalized();elbow=start+u*along+p*h
    aim(r,upper,elbow-start);aim(r,lower,end-elbow)
    return (end-target).length

def interp(keys,t):
    for a,b in zip(keys,keys[1:]):
        if t<=b[0]+1e-8:
            u=max(0,min(1,(t-a[0])/(b[0]-a[0])));u=u*u*(3-2*u)
            return a[1]*(1-u)+b[1]*u,Vector(a[2]).lerp(Vector(b[2]),u),Vector(a[3]).lerp(Vector(b[3]),u)
    return keys[-1][1],Vector(keys[-1][2]),Vector(keys[-1][3])

def pose(r,clip,t,ref):
    bench='Bench' in clip;lean,right,left=interp(SPEC[clip]['keys'],t)
    for b in r.pose.bones:b.matrix_basis=Matrix.Identity(4)
    bpy.context.view_layer.update()
    pelvis=r.pose.bones['pelvis'];rest=pelvis.bone.matrix_local
    # User approved moving hips forward (2026-12-01) to clear the .45 m seat.
    hip=Vector((.006*math.sin(2*math.pi*t/5) if not bench else 0,SPEC[clip]['hip_y'] if bench else rest.translation.y,ref['pelvis_z']+.018 if bench else rest.translation.z))
    pelvis.matrix=rest.copy();mat=rest.copy();mat.translation=hip;pelvis.matrix=mat;bpy.context.view_layer.update()
    # Articulated lumbar bend; absolute deltas avoid accumulated spinal twist.
    for n,f in [('pelvis',.75 if bench else .12),('spine_01',.95 if bench else .48),('spine_02',1 if bench else .80),('spine_03',1),('clavicle_l',1),('clavicle_r',1),('neck_01',.85),('head',.72)]:
        angle=lean*f+(SPEC[clip].get('pelvis_tilt',0)*(1-min(1,lean/SPEC[clip]['tilt_fade_degrees'])) if n=='pelvis' and bench else 0)
        rotbone(r,n,Quaternion((1,0,0),math.radians(angle)))
        if n=='pelvis':
            mat=pelvis.matrix.copy();mat.translation=hip;pelvis.matrix=mat;bpy.context.view_layer.update()
    if not bench:
        nod=12*math.sin(math.pi*t/SPEC[clip]['seconds'])**2
        rotbone(r,'neck_01',Quaternion((1,0,0),math.radians(lean*.85+nod*.3)))
        rotbone(r,'head',Quaternion((1,0,0),math.radians(lean*.72+nod)))
    if bench and t>5.8:
        look=math.radians(14)*math.sin(math.pi*(t-5.8)/1.2)**2
        rotbone(r,'head',Quaternion((0,0,1),look))
    if bench:
        for target in [right,left]:
            u=max(0,min(1,(.70-target.z)/.17));u=u*u*(3-2*u)
            target.y=target.y*(1-u)+min(target.y,-.39)*u
    errors=[]
    for side,sgn in [('l',1),('r',-1)]:
        fb=r.data.bones['foot_'+side];target=fb.head_local.copy()
        if bench:target.y=SPEC[clip]['foot_y']
        errors.append(solve(r,'thigh_'+side,'calf_'+side,target,(0,-1,.1)))
        rotbone(r,'foot_'+side,Quaternion());rotbone(r,'ball_'+side,Quaternion())
    for side,target,sgn in [('r',right,-1),('l',left,1)]:
        errors.append(solve(r,'upperarm_'+side,'lowerarm_'+side,target,(sgn*.8,.5,-.4)))
        # Fingers point toward task; moderate curl is added in each phalanx.
        direction=Vector((0,-.70,.70)) if not bench and target.z>1.25 else Vector((0,-.65,-.76))
        aim(r,'hand_'+side,direction)
        for b in r.pose.bones:
            if b.name.endswith('_'+side) and any(b.name.startswith(x) for x in ['index_','middle_','ring_','pinky_']):
                b.rotation_quaternion=Quaternion((1,0,0),math.radians(12 if target.z>1.25 else 18))
    bpy.context.view_layer.update();return max(errors)

def assign(r,a):
    r.animation_data_create();r.animation_data.action=a
    if a.slots:r.animation_data.action_slot=a.slots[0]

def build(ref):
    r,m=load_member();sc=bpy.context.scene;sc.render.fps=25;sc.unit_settings.system='METRIC';sc.unit_settings.scale_length=1
    result={'reference':ref,'clips':{},'spec':SPEC,'source_sha256':{str(p.relative_to(ROOT)):hashlib.sha256(p.read_bytes()).hexdigest() for p in [ROOT/'ArtSource/Characters/Member_A.blend',ROOT/'Assets/Trainoro/Art/Animations/Own/Member_A@TT_Rally_Forehand.fbx']}}
    for name,spec in SPEC.items():
        a=bpy.data.actions.new(name);a.use_fake_user=True;assign(r,a);end=1+25*spec['seconds'];err=0
        for f in range(1,end+1):
            sc.frame_set(f);err=max(err,pose(r,name,(f-1)/25,ref))
            for b in r.pose.bones:
                for path in ['location','rotation_quaternion','scale']:b.keyframe_insert(data_path=path,frame=f,group=b.name)
        # Dense samples are exact FK with linear interpolation between 25 fps samples.
        for layer in a.layers:
            for strip in layer.strips:
                for bag in strip.channelbags:
                    for fc in bag.fcurves:
                        for k in fc.keyframe_points:k.interpolation='LINEAR'
        a['spec_seconds']=spec['seconds'];a['source']='Own hand-authored task-space keys, analytic FK bake'
        result['clips'][name]={'frames':[1,end],'seconds':spec['seconds'],'max_unreachable_target_m':err}
    assign(r,bpy.data.actions['TT_Locker_Use']);sc.frame_start=1;sc.frame_end=126;sc.frame_set(1)
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'ChangingAnims.blend'))
    for name in SPEC:
        sc.name=name
        a=bpy.data.actions[name];assign(r,a);sc.frame_start=1;sc.frame_end=1+25*SPEC[name]['seconds'];sc.frame_set(1)
        bpy.ops.object.select_all(action='DESELECT');r.select_set(True);bpy.context.view_layer.objects.active=r
        bpy.ops.export_scene.fbx(filepath=str(OUT/'export'/('Member_A@'+name+'.fbx')),use_selection=True,object_types={'ARMATURE'},
            apply_scale_options='FBX_SCALE_ALL',bake_space_transform=False,axis_forward='-Z',axis_up='Y',
            add_leaf_bones=False,use_armature_deform_only=True,armature_nodetype='NULL',bake_anim=True,
            bake_anim_use_all_actions=False,bake_anim_use_nla_strips=False,bake_anim_force_startend_keying=True,bake_anim_simplify_factor=0.,bake_anim_step=1.,path_mode='AUTO')
    (OUT/'review/build_summary.json').write_text(json.dumps(result,indent=2));return result

def box_intersections(me,lo,hi):
    """Clip triangles against an interior AABB (0.1 mm contact tolerance)."""
    me.calc_loop_triangles()
    v=np.empty(len(me.vertices)*3,dtype=np.float32);me.vertices.foreach_get('co',v);v=v.reshape(-1,3)
    t=np.empty(len(me.loop_triangles)*3,dtype=np.int32);me.loop_triangles.foreach_get('vertices',t);t=t.reshape(-1,3)
    xyz=v[t];lo=np.array(lo)+.0001;hi=np.array(hi)-.0001
    candidates=xyz[np.all(xyz.max(axis=1)>lo,axis=1)&np.all(xyz.min(axis=1)<hi,axis=1)]
    count=0
    for tri in candidates:
        poly=[Vector(p) for p in tri]
        for axis in range(3):
            for bound,sign in [(lo[axis],1),(hi[axis],-1)]:
                clipped=[]
                for a,b in zip(poly,poly[1:]+poly[:1]):
                    da=(a[axis]-bound)*sign;db=(b[axis]-bound)*sign
                    if da>=0:clipped.append(a)
                    if (da<0)!=(db<0):clipped.append(a.lerp(b,da/(da-db)))
                poly=clipped
                if not poly:break
            if not poly:break
        if len(poly)>2 and sum((poly[i]-poly[0]).cross(poly[i+1]-poly[0]).length for i in range(1,len(poly)-1))>1e-10:count+=1
    return count

def checks(summary):
    r=bpy.data.objects['Member_A'];m=bpy.data.objects['Member_A_Mesh'];sc=bpy.context.scene
    result={'fps':25,'reference':summary['reference'],'clips':{},'bone_count':len(r.data.bones)}
    for name,spec in SPEC.items():
        assign(r,bpy.data.actions[name]);end=1+25*spec['seconds'];feet={s:[] for s in ['l','r']};pelvis=[];reach=[];body=[];seats=[];seat_tris=[];locker_tris=[];roots=[];first=None;seam=0;locseam=0
        hand_names={b.name for b in r.data.bones if b.name.startswith(('hand_','index_','middle_','ring_','pinky_','thumb_'))}
        # A vertex belongs to the hand only when most of its deform weight is in hand/fingers.
        hands=[]
        for v in m.data.vertices:
            hands.append(sum(g.weight for g in v.groups if m.vertex_groups[g.group].name in hand_names)>.5)
        for f in range(1,end+1):
            sc.frame_set(f);bpy.context.view_layer.update()
            for s in feet:feet[s].append(r.pose.bones['foot_'+s].head.copy())
            pelvis.append(r.pose.bones['pelvis'].head.z);roots.append(r.matrix_world@r.pose.bones['Root'].head)
            for b in r.pose.bones:
                if b.name in hand_names:reach.extend([-b.head.y,-b.tail.y])
            if f==1:first={b.name:(b.matrix.to_quaternion(),b.head.copy()) for b in r.pose.bones}
            if f==end:
                seam=max(math.degrees(first[b.name][0].rotation_difference(b.matrix.to_quaternion()).angle) for b in r.pose.bones)
                locseam=max((first[b.name][1]-b.head).length for b in r.pose.bones)
            ev=m.evaluated_get(bpy.context.evaluated_depsgraph_get());me=ev.to_mesh()
            if 'Locker' in name:
                body.append(max(-v.co.y for v,h in zip(me.vertices,hands) if not h))
                reach.append(max(-v.co.y for v,h in zip(me.vertices,hands) if h))
                locker_tris.append(sum(box_intersections(me,lo,hi) for lo,hi in [((-.325,-.74,0),(.325,-.70,1.6)),((-.36,-.72,0),(-.32,-.42,1.6)),((.32,-.72,0),(.36,-.42,1.6)),((-.325,-.72,1.2975),(.325,-.42,1.3225))]))
            else:
                # Seat spans x +/- .60, y +/- .20, top .45; legs in front exempt.
                seats.append(sum(1 for v in me.vertices if abs(v.co.x)<.5999 and -.1999<v.co.y<.1999 and .05<v.co.z<.4499))
                seat_tris.append(box_intersections(me,(-.60,-.20,.05),(.60,.20,.45)))
            ev.to_mesh_clear()
        drift={s:max((a-b).length for a in pts for b in pts) for s,pts in feet.items()}
        rec={'frames':[1,end],'seconds':spec['seconds'],'foot_drift_m':drift,'loop_seam_max_rotation_deg':seam,'loop_seam_max_position_m':locseam,'root_motion_m':max((p-roots[0]).length for p in roots),'max_unreachable_target_m':summary['clips'][name]['max_unreachable_target_m']}
        if 'Locker' in name:rec.update(max_hand_forward_m=max(reach),max_nonhand_mesh_forward_m=max(body),locker_solid_intersecting_triangles_max=max(locker_tris))
        else:rec.update(pelvis_z_min_m=min(pelvis),pelvis_z_max_m=max(pelvis),pelvis_difference_reference_m=max(abs(z-summary['reference']['pelvis_z']) for z in pelvis),seat_intruding_vertices_max=max(seats),seat_intersecting_triangles_max=max(seat_tris),approved_hip_y_m=spec['hip_y'],foot_y_m=spec['foot_y'],start_thigh_angle_deg=math.degrees(math.asin((r.pose.bones['thigh_l'].tail-r.pose.bones['thigh_l'].head).normalized().z)))
        result['clips'][name]=rec
    # Required existing-mesh QA gate, retaining its raw warnings.
    sys.path.insert(0,'/home/hsn548/.claude/plugins/cache/blender-agent-skills/blender-agent-skills/1.1.0/skills/blender-asset-qa/scripts')
    import qa_check
    assign(r,bpy.data.actions['TT_Locker_Use']);sc.frame_set(1)
    result['mesh_qa']=qa_check.run(objects=[m.name],profile='game')
    result['source_rest_mesh_qa']=qa_check.run(objects=[m.name],profile='game',no_modifiers=True)
    result['reference_pose_note']='Raw UAL1 thigh angle is recorded for review; Member_A has shorter calves. User approved shifting hips forward to clear the bench; pelvis height remains within 2 cm.'
    result['body']={'mesh':m.name,'triangles':sum(len(p.vertices)-2 for p in m.data.polygons),'materials':len(m.data.materials),'textures':{i.name:list(i.size) for i in bpy.data.images if i.type=='IMAGE' and i.size[0]},'dimensions_at_locker_start_m':list(m.dimensions)}
    result['source_sha256']=summary['source_sha256']
    result['animation_limits_pass']=all(max(c['foot_drift_m'].values())<.01 and c['loop_seam_max_rotation_deg']<1 and c['root_motion_m']<1e-6 for c in result['clips'].values()) and result['clips']['TT_Locker_Use']['max_hand_forward_m']<=.45 and result['clips']['TT_Locker_Use']['max_nonhand_mesh_forward_m']<=.42 and result['clips']['TT_Bench_ChangeShoes']['pelvis_difference_reference_m']<=.02 and result['clips']['TT_Bench_ChangeShoes']['seat_intersecting_triangles_max']==0 and result['clips']['TT_Locker_Use']['locker_solid_intersecting_triangles_max']==0
    (OUT/'review/checks.json').write_text(json.dumps(result,indent=2));assert result['animation_limits_pass'],result['clips']
    return result

def renders():
    r=bpy.data.objects['Member_A'];m=bpy.data.objects['Member_A_Mesh'];sc=bpy.context.scene
    sc.render.engine='BLENDER_WORKBENCH';sc.render.resolution_x=320;sc.render.resolution_y=400;sc.render.resolution_percentage=100
    sc.display.shading.light='STUDIO';sc.display.shading.color_type='TEXTURE';sc.display.shading.show_shadows=True;sc.display.shading.show_cavity=True
    sc.world=sc.world or bpy.data.worlds.new('ReviewWorld');sc.display.shading.background_type='WORLD';sc.world.color=(.18,.18,.18);sc.render.image_settings.file_format='PNG';sc.render.film_transparent=False
    def box(name,loc,scale,color):
        bpy.ops.mesh.primitive_cube_add(size=1,location=loc);o=bpy.context.object;o.name=name;o.scale=scale;o.color=(*color,1)
        mat=bpy.data.materials.new(name);mat.diffuse_color=(*color,1);o.data.materials.append(mat);return o
    floor=box('ReviewFloor',(0,0,-.035),(3,3,.06),(.28,.29,.30))
    # Locker is open: side walls/back, shelf and a visibly part-open door, not a solid obstruction.
    locker=[box('LockerBack',(0,-.72,.8),(.65,.04,1.6),(.27,.40,.48)),box('LockerSideL',(-.34,-.57,.8),(.04,.30,1.6),(.38,.51,.58)),box('LockerSideR',(.34,-.57,.8),(.04,.30,1.6),(.38,.51,.58)),box('LockerShelf',(0,-.57,1.31),(.65,.30,.025),(.43,.48,.50))]
    door=box('LockerOpenDoor',(-.48,-.32,.8),(.03,.42,1.6),(.33,.46,.54));door.rotation_euler.z=math.radians(-38);locker.append(door)
    bench=box('BenchSeat',(0,0,.415),(1.2,.4,.07),(.45,.28,.13));legs=[box('BenchLeg'+str(i),(x,0,.20),(.05,.30,.4),(.2,.22,.24)) for i,x in enumerate([-.48,.48])]
    camdata=bpy.data.cameras.new('ReviewCamera');cam=bpy.data.objects.new('ReviewCamera',camdata);sc.collection.objects.link(cam);sc.camera=cam;camdata.type='ORTHO';camdata.ortho_scale=2.4
    for name in SPEC:
        isbench='Bench' in name
        for o in locker:o.hide_render=isbench
        for o in [bench]+legs:o.hide_render=not isbench
        assign(r,bpy.data.actions[name]);end=1+SPEC[name]['seconds']*25
        for view,pos in [('front',(0,-4,1.9)),('side',(4,0,1.5))]:
            cam.location=pos;target=Vector((0,-.15,.80));cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler()
            locker[0].hide_render=isbench or view=='front'
            for i in range(8):
                frame=round(1+(end-1)*i/7);sc.frame_set(frame);sc.render.filepath=str(OUT/'review'/f'{name}_{view}_{i:02d}.png');bpy.ops.render.render(write_still=True)
        # Quarter-front preview, every other frame; omit duplicated final seam pose.
        for ob in locker:ob.hide_render=isbench
        if not isbench:
            locker[0].hide_render=True;locker[2].hide_render=True
        cam.location=(3,-4,2.1);cam.rotation_euler=(Vector((0,-.15,.80))-cam.location).to_track_quat('-Z','Y').to_euler()
        for i,frame in enumerate(range(1,end,2)):
            sc.frame_set(frame);sc.render.filepath=str(OUT/'review'/f'{name}_loop_{i:03d}.png');bpy.ops.render.render(write_still=True)
        n=len(range(1,end,2));rate=n/SPEC[name]['seconds']
        subprocess.run(['ffmpeg','-hide_banner','-loglevel','error','-y','-framerate',str(rate),'-i',str(OUT/'review'/f'{name}_loop_%03d.png'),'-c:v','libx264','-pix_fmt','yuv420p','-crf','22',str(OUT/'review'/f'{name}.mp4')],check=True)
    compose_reviews()


def compose_reviews():
    # Use system Pillow for labelling; no additional Blender process.
    source=r'''import sys,json
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
folder=Path(sys.argv[1]);spec=json.loads(sys.argv[2])
fontpath='/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf'
font=ImageFont.truetype(fontpath,15);small=ImageFont.truetype(fontpath,12)
for name,conf in spec.items():
    canvas=Image.new('RGB',(8*320,2*430+55),(32,34,38));d=ImageDraw.Draw(canvas)
    title=name+' | 25 fps | '+str(conf['seconds'])+' s | front (top), side (bottom)'
    if 'Locker' in name:title+=' | locker back removed in front view'
    d.text((12,10),title,font=font,fill='white')
    for row,view in enumerate(['front','side']):
        for i in range(8):
            img=Image.open(folder/f'{name}_{view}_{i:02d}.png').convert('RGB');canvas.paste(img,(i*320,55+row*430))
            frame=round(1+conf['seconds']*25*i/7)
            d.text((i*320+8,55+row*430+403),f'{view} | frame {frame} | {(frame-1)/25:.2f} s',font=small,fill='white')
    canvas.save(folder/f'{name}_contact_sheet.png')
'''
    subprocess.run(['python3','-c',source,str(OUT/'review'),json.dumps(SPEC)],check=True)


def verify_exports():
    report={}
    paths={'reference':ROOT/'Assets/Trainoro/Art/Animations/Own/Member_A@TT_Rally_Forehand.fbx'}
    paths.update({name:OUT/'export'/('Member_A@'+name+'.fbx') for name in SPEC})
    baseline=None
    for name,path in paths.items():
        clean();bpy.context.scene.render.fps=25
        for a in list(bpy.data.actions):bpy.data.actions.remove(a)
        bpy.ops.import_scene.fbx(filepath=str(path),use_anim=True)
        r=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
        bones={b.name:b.parent.name if b.parent else None for b in r.data.bones}
        if name=='reference':baseline=bones
        acts=list(bpy.data.actions)
        rec={'file':str(path.relative_to(ROOT)),'bytes':path.stat().st_size,'bones':len(bones),'bone_hierarchy':bones,'hierarchy_matches_rally':bones==baseline,'actions':[{'name':a.name,'frames':list(a.frame_range)} for a in acts],'fps':bpy.context.scene.render.fps}
        if name!='reference':
            assert bones==baseline,rec
            assert len(acts)==1,rec
            a=acts[0];assert a.name.endswith(name),rec
            assert abs(a.frame_range[1]-a.frame_range[0]-25*SPEC[name]['seconds'])<.01,rec
            assert bpy.context.scene.render.fps==25,rec
            r.animation_data.action=a
            if a.slots:r.animation_data.action_slot=a.slots[0]
            pts={n:[] for n in ['Root','foot_l','foot_r']};poses=[]
            start,end=map(lambda x:round(x),a.frame_range)
            for f in range(start,end+1):
                bpy.context.scene.frame_set(f);bpy.context.view_layer.update()
                for n in pts:pts[n].append(r.matrix_world@r.pose.bones[n].head)
                if f in [start,end]:poses.append({b.name:(b.matrix.to_quaternion(),b.head.copy()) for b in r.pose.bones})
            rec['root_drift_m']=max((p-pts['Root'][0]).length for p in pts['Root'])
            rec['foot_drift_m']={n:max((p-q).length for p in v for q in v) for n,v in pts.items() if n!='Root'}
            rec['seam_deg']=max(math.degrees(poses[0][n][0].rotation_difference(poses[1][n][0]).angle) for n in poses[0])
            rec['seam_position_m']=max((poses[0][n][1]-poses[1][n][1]).length for n in poses[0])
            assert rec['root_drift_m']<.00001 and max(rec['foot_drift_m'].values())<.01 and rec['seam_deg']<1,rec
        report[name]=rec
    (OUT/'review/export_verification.json').write_text(json.dumps(report,indent=2))
    return report

if __name__=='__main__':
    try:
        if args.verify:
            summary=verify_exports()
        elif args.render:
            bpy.ops.wm.open_mainfile(filepath=str(OUT/'ChangingAnims.blend'));renders();summary={'contact_sheets':2,'mp4_previews':2,'fps':25}
        else:
            ref=reference();summary=build(ref);summary=checks(summary)
        compact={k:v for k,v in summary.items() if k not in ['reference','mesh_qa','source_rest_mesh_qa']}
        print('@@JSON@@'+json.dumps(compact));sys.stdout.flush();sys.stderr.flush()
        # Some installed UI/audio add-ons hang during Blender shutdown. All writes are synchronous above.
        os._exit(0)
    except BaseException:
        import traceback;traceback.print_exc();sys.stdout.flush();sys.stderr.flush();os._exit(1)
