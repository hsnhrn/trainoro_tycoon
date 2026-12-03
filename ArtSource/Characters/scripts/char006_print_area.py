"""CHAR-006 sponsor masks, measured from unchanged CHAR-005 meshes.
python3 ArtSource/Characters/scripts/char006_print_area.py --stage candidate
Rebuilds candidates, QA and review renders; never writes exports by default.
After explicit approval of the UV-aspect exception:
  python3 .../char006_print_area.py --stage publish --allow-uv-aspect-exception
Bottom-origin UV; rotation is CCW in UV from canonical text right/up axes.
Dependencies: host Python numpy/Pillow; Blender's existing numpy/OpenImageIO.
Existing source masks are snapshotted once; R/G bytes always come from them.
"""
import sys,json,hashlib,os,argparse
from pathlib import Path
import numpy as np
ROOT=Path(__file__).resolve().parents[1]
REV=ROOT/'review/char006'
REV.mkdir(parents=True,exist_ok=True)
NAMES=['Member_A_v2','Member_B','Member_C','Member_D','Member_E']

def raster(obj):
    import numpy as np
    me=obj.data;me.calc_loop_triangles();uv=me.uv_layers.active
    xyz=np.full((1024,1024,3),np.nan);face=np.full((1024,1024),-1,int)
    for t in me.loop_triangles:
        pts=np.array([uv.data[i].uv[:] for i in t.loops])*1024
        a,b,c=pts;cross=lambda a,b:a[...,0]*b[...,1]-a[...,1]*b[...,0];den=cross(b-a,c-a)
        if abs(den)<1e-10:continue
        x0,y0=np.floor(pts.min(0)).astype(int).clip(0,1023);x1,y1=np.ceil(pts.max(0)).astype(int).clip(0,1023)
        yy,xx=np.mgrid[y0:y1+1,x0:x1+1];p=np.stack((xx+.5,yy+.5),-1)
        v=cross(p-a,c-a)/den;w=cross(b-a,p-a)/den;u=1-v-w;inside=(u>=-1e-7)&(v>=-1e-7)&(w>=-1e-7)
        co=np.array([obj.matrix_world@me.vertices[i].co for i in t.vertices]);pos=u[:,:,None]*co[0]+v[:,:,None]*co[1]+w[:,:,None]*co[2]
        xyz[y0:y1+1,x0:x1+1][inside]=pos[inside];face[y0:y1+1,x0:x1+1][inside]=t.polygon_index
    return xyz,face

def diagnostic(name):
    import bpy,numpy as np
    from render_sportswear import reset
    bpy.ops.wm.open_mainfile(filepath=str(ROOT/(name+'.blend')));rig=bpy.data.objects[name];reset(rig)
    data={'neck':rig.data.bones['neck_01'].head_local.z,'objects':{}}
    for design in ['Sport1','Sport2','Sport3']:
        obj=bpy.data.objects[name+'_Outfit_'+design];xyz,face=raster(obj)
        np.savez_compressed(REV/(name+'_'+design+'_surface.npz'),xyz=xyz,face=face)
        mask=(xyz[:,:,1]<-.04)&(abs(xyz[:,:,0])<.14)&(xyz[:,:,2]>data['neck']-.24)&(xyz[:,:,2]<data['neck']-.08)
        yy,xx=np.where(mask);data['objects'][design]={'bbox':[[int(xx.min()),int(yy.min())],[int(xx.max()),int(yy.max())]],'matrix':list(map(list,obj.matrix_world))}
    (REV/(name+'_diagnostic.json')).write_text(json.dumps(data,indent=2));print(data,flush=True)

def sample(xyz,us,vs):
    xx,yy=np.meshgrid(np.array(us)-.5,np.array(vs)-.5);x=np.floor(xx).astype(int);y=np.floor(yy).astype(int);a=(xx-x)[...,None];b=(yy-y)[...,None]
    return (xyz[y,x]*(1-a)+xyz[y,x+1]*a)*(1-b)+(xyz[y+1,x]*(1-a)+xyz[y+1,x+1]*a)*b

def measure(xyz,box,rot):
    x0,y0,x1,y1=box;p=sample(xyz,np.linspace(x0,x1,25),np.linspace(y0,y1,25))
    uh=np.linalg.norm(np.diff(p,axis=1),axis=2).sum(1);vh=np.linalg.norm(np.diff(p,axis=0),axis=2).sum(0)
    width,height=(vh,uh) if rot else (uh,vh)
    return float(width.mean()),float(height.mean()),p,width,height

def plan(name):
    from PIL import Image
    j=json.loads((REV/(name+'_diagnostic.json')).read_text());m=np.array(Image.open(ROOT/'export'/name/(name+'_OutfitsMask.png')))[::-1];result={}
    for design in ['Sport1','Sport2','Sport3']:
        xyz=np.load(REV/(name+'_'+design+'_surface.npz'))['xyz'];neck=j['neck']+j['objects'][design]['matrix'][2][3]
        collar=float(xyz[:,:,2][(abs(xyz[:,:,0])<.025)&(xyz[:,:,1]<-.04)&(xyz[:,:,2]>neck-.15)].max())
        targetz=collar-.125
        err=xyz[:,:,0]**2+(xyz[:,:,2]-targetz)**2;err[(xyz[:,:,1]>-.03)|~np.isfinite(err)]=np.inf;v,u=np.unravel_index(err.argmin(),err.shape)
        du=xyz[v,u+1]-xyz[v,u];dv=xyz[v+1,u]-xyz[v,u];rot=270 if abs(dv[0])>abs(du[0]) else 0
        sx=np.linalg.norm(du);sy=np.linalg.norm(dv);ww=round((.08 if rot else .24)/sx);hh=round((.24 if rot else .08)/sy)
        safe=(m[:,:,0]==255)&(m[:,:,1]==0)&np.isfinite(xyz).all(2)&(xyz[:,:,1]<-.035)&(abs(xyz[:,:,0])<.145)
        padded=np.pad(safe.astype(int),((1,0),(1,0))).cumsum(0).cumsum(1)
        def valid(x0,y0,x1,y1):
            x0-=2;y0-=2;x1+=2;y1+=2
            return padded[y1,x1]-padded[y0,x1]-padded[y1,x0]+padded[y0,x0]==(x1-x0)*(y1-y0)
        candidates=[]
        for w in range(max(4,ww-7),ww+8):
          for h in range(max(4,hh-7),hh+8):
           for dx in range(-4,5):
            for dy in range(-4,5):
             x0=int(u-w//2+dx);y0=int(v-h//2+dy);box=[x0,y0,x0+w,y0+h]
             if not valid(*box):continue
             width,height,pts,ws,hs=measure(xyz,box,rot)
             if not (.215<=width<=.265 and .068<=height<=.091 and 2.85<=width/height<=3.15):continue
             cx=pts[:,:,0].mean();top=pts[:,:,2].max();clear=collar-top
             if abs(cx)>.009 or not .078<=clear<=.105:continue
             score=abs(width-.24)*2+abs(width/height-3)*.07+abs(clear-.09)+abs(cx)*3
             candidates.append((score,box,width,height,float(clear),float(cx),float(ws.min()),float(ws.max()),float(hs.min()),float(hs.max())))
        if not candidates:raise RuntimeError('No candidate '+name+' '+design)
        best=min(candidates);_,box,width,height,clear,cx,wmin,wmax,hmin,hmax=best
        result[design]={'pixels_bottom_origin':box,'rect':[q/1024 for q in box],'rotation':rot,'upright':'+u' if rot else '+v','width_m':width,'height_m':height,'physical_aspect':width/height,'oriented_uv_aspect':(box[3]-box[1])/(box[2]-box[0]) if rot else (box[2]-box[0])/(box[3]-box[1]),'collar_clearance_m':clear,'centre_x_m':cx,'width_range_m':[wmin,wmax],'height_range_m':[hmin,hmax]}
    (REV/(name+'_plan.json')).write_text(json.dumps(result,indent=2));print(name,[(d,x['pixels_bottom_origin'],round(x['physical_aspect'],3),round(x['oriented_uv_aspect'],3)) for d,x in result.items()],flush=True)
    return result

GLYPHS={
'S':['01111','10000','10000','01110','00001','00001','11110'],
'P':['11110','10001','10001','11110','10000','10000','10000'],
'O':['01110','10001','10001','10001','10001','10001','01110'],
'N':['10001','11001','11001','10101','10011','10011','10001'],
'R':['11110','10001','10001','11110','10100','10010','10001'],
'A':['01110','10001','10001','11111','10001','10001','10001'],
'M':['10001','11011','10101','10101','10001','10001','10001'],
'E':['11111','10000','10000','11110','10000','10000','11111'],
' ':['00000']*7}

def prepare(name):
    import numpy as np
    from PIL import Image
    planned=json.loads((REV/(name+'_plan.json')).read_text())
    source=np.array(Image.open(ROOT/'work/char006_inputs'/(name+'_OutfitsMask.png')))
    arr=source[::-1].copy();arr[:,:,2]=0
    data={'body':name,'texture':1024,'designs':{d:{k:p[k] for k in ['rect','rotation','upright']} for d,p in planned.items()}}
    jp=REV/(name+'_PrintRects.json');jp.write_text(json.dumps(data,indent=2)+'\n')
    # Read the saved JSON for preview placement, including the reported rotation.
    data=json.loads(jp.read_text())
    tex=np.array(Image.open(ROOT/'export'/name/(name+'_Outfits.png')))[::-1].copy()
    r=arr[:,:,0]/255.;g=arr[:,:,1]/255.;lum=tex[:,:,:3].max(2)/255.
    for mask,col in [(r,[.93,.74,.34]),(g,[.1,.19,.3])]:
        tex[:,:,:3]=tex[:,:,:3]*(1-mask[:,:,None])+lum[:,:,None]*np.array(col)*255*mask[:,:,None]
    tex=np.array(Image.fromarray(tex).resize((4096,4096),Image.Resampling.NEAREST))
    glyph=np.concatenate([np.array([[int(v) for v in row] for row in GLYPHS[c]],dtype=np.uint8) if i==0 else np.pad(np.array([[int(v) for v in row] for row in GLYPHS[c]],dtype=np.uint8),((0,0),(1,0))) for i,c in enumerate('SPONSOR NAME')],axis=1)
    for d,p in data['designs'].items():
        x0,y0,x1,y1=[round(q*1024) for q in p['rect']];arr[y0:y1,x0:x1,2]=255
        # Work in text orientation, then rotate counter-clockwise in bottom-origin UV.
        w,h=(4*(y1-y0),4*(x1-x0)) if p['rotation'] in [90,270] else (4*(x1-x0),4*(y1-y0))
        ink=np.zeros((h,w),np.uint8);gw=w-16;gh=max(7,round(h*.28))
        resized=np.array(Image.fromarray(glyph*255).resize((gw,gh),Image.Resampling.NEAREST))[::-1]
        ink[(h-gh)//2:(h-gh)//2+gh,8:8+gw]=resized
        # np.rot90 is visually CCW in a top-origin array: reverse its sign for UV arrays.
        ink=np.rot90(ink,k=-p['rotation']//90)
        patch=tex[y0*4:y1*4,x0*4:x1*4,:3];patch[ink>0]=[0,0,0]
    assert np.array_equal(arr[:,:,:2],source[::-1,:,:2])
    assert not np.any((arr[:,:,2]>0)&((arr[:,:,0]!=255)|(arr[:,:,1]!=0)))
    assert not arr[:512,:512,2].any()
    Image.fromarray(arr[::-1]).save(REV/(name+'_OutfitsMask.png'))
    Image.fromarray(tex[::-1]).save(REV/(name+'_TestPrint.png'))

def render(name):
    import bpy,numpy as np
    from mathutils import Vector
    from render_sportswear import reset,setup,shot
    from char005_review import unshadowed_preview,apply
    from check_cloth_hair import forehand_frames
    bpy.ops.wm.open_mainfile(filepath=str(ROOT/(name+'.blend')))
    rig=bpy.data.objects[name];body=bpy.data.objects[name+'_Body'];start=rig.location.copy();reset(rig)
    data=json.loads((REV/(name+'_PrintRects.json')).read_text())
    for obj in bpy.context.scene.objects:
        if obj.type=='MESH':obj.hide_render=True
    body.hide_render=False;body.hide_set(False)
    body.data.materials[0]=unshadowed_preview('CHAR006 body',ROOT/'export'/name/(name+'_Atlas.png'))
    mat=unshadowed_preview('CHAR006 test print',REV/(name+'_TestPrint.png'))
    for node in mat.node_tree.nodes:
        if node.type=='TEX_IMAGE':node.interpolation='Closest'
    sources=json.loads((ROOT/'review/cloth_pose_sources.json').read_text())
    action,frames=forehand_frames(rig)
    poses=[('idle',('ual',sources['idle'])),('rally',('action',(action,frames['forehand_contact'])))]
    sc,cam=setup();sc.render.resolution_x=600;sc.render.resolution_y=640;sc.cycles.samples=4;sc.render.threads=2
    for design,p in data['designs'].items():
        obj=bpy.data.objects[name+'_Outfit_'+design];obj.hide_render=False;obj.hide_set(False);obj.data.materials[0]=mat
        uv=obj.data.uv_layers.active;u0,v0,u1,v1=p['rect'];ids=set()
        for f in obj.data.polygons:
            if any(u0<=uv.data[i].uv.x<=u1 and v0<=uv.data[i].uv.y<=v1 for i in f.loop_indices):ids.update(f.vertices)
        if not ids:
            # Select polygons intersecting the print rect, including larger triangles.
            for f in obj.data.polygons:
                us=[uv.data[i].uv.x for i in f.loop_indices];vs=[uv.data[i].uv.y for i in f.loop_indices]
                if min(us)<=u1 and max(us)>=u0 and min(vs)<=v1 and max(vs)>=v0:ids.update(f.vertices)
        for label,source in poses:
            apply(rig,source,start)
            ev=obj.evaluated_get(bpy.context.evaluated_depsgraph_get());me=ev.to_mesh()
            center=sum((obj.matrix_world@me.vertices[i].co for i in ids),Vector())/len(ids);ev.to_mesh_clear()
            target=center+Vector((0,0,.065))
            shot(sc,cam,'char006/'+name+'_'+design+'_'+label+'.png',target+Vector((0,-5,0)),target,.78)
        obj.hide_render=True;obj.hide_set(True)
    (REV/(name+'_poses.json')).write_text(json.dumps({'idle_clip':sources['idle']['clip'],'idle_frame':sources['idle']['frame'],'rally_action':action.name,'rally_frame':frames['forehand_contact'],'camera':'world front -Y, orthographic torso crop 0.78 m'},indent=2))

def geometry(name):
    import bpy,numpy as np
    from render_sportswear import reset
    bpy.ops.wm.open_mainfile(filepath=str(ROOT/(name+'.blend')));reset(bpy.data.objects[name])
    planned=json.loads((REV/(name+'_plan.json')).read_text());result={}
    for design,p in planned.items():
        obj=bpy.data.objects[name+'_Outfit_'+design];me=obj.data;me.calc_loop_triangles();uv=me.uv_layers.active
        x0,y0,x1,y1=p['pixels_bottom_origin'];xx,yy=np.meshgrid(np.linspace(x0,x1,49),np.linspace(y0,y1,49));q=np.stack((xx,yy),-1)
        world=np.full((*xx.shape,3),np.nan);normals=[];counts=np.zeros(xx.shape,int)
        cross=lambda a,b:a[...,0]*b[...,1]-a[...,1]*b[...,0]
        for tri in me.loop_triangles:
            a,b,c=np.array([uv.data[i].uv[:] for i in tri.loops])*1024
            if max(a[0],b[0],c[0])<x0 or min(a[0],b[0],c[0])>x1 or max(a[1],b[1],c[1])<y0 or min(a[1],b[1],c[1])>y1:continue
            den=cross(b-a,c-a)
            if abs(den)<1e-10:continue
            v=cross(q-a,c-a)/den;w=cross(b-a,q-a)/den;u=1-v-w;inside=(u>=-1e-8)&(v>=-1e-8)&(w>=-1e-8)
            if not inside.any():continue
            co=np.array([obj.matrix_world@me.vertices[i].co for i in tri.vertices]);pos=u[:,:,None]*co[0]+v[:,:,None]*co[1]+w[:,:,None]*co[2]
            world[inside]=pos[inside];counts[inside]+=1;normals.append(tri.normal.y)
        assert np.isfinite(world).all(),(name,design,'uncovered print samples')
        assert world[:,:,1].max()<-.035 and max(normals)<-.1,(name,design,'not exclusively front-facing')
        edgeuv={}
        for f in me.polygons:
            for i,li in enumerate(f.loop_indices):
                ni=f.loop_indices[(i+1)%len(f.loop_indices)];edge=me.loops[li].edge_index
                a=np.array(uv.data[li].uv)*1024;b=np.array(uv.data[ni].uv)*1024
                pair=tuple(sorted([tuple(a),tuple(b)]));edgeuv.setdefault(edge,[]).append((pair,a,b))
        segments=[]
        for entries in edgeuv.values():
            if len(entries)!=2 or entries[0][0]!=entries[1][0]:segments.extend((a,b) for _,a,b in entries)
        corners=np.array([[x0,y0],[x1,y0],[x1,y1],[x0,y1]],float);gap=1e9
        for a,b in segments:
            delta=b-a;t=np.clip(((corners-a)*delta).sum(1)/max(1e-20,(delta*delta).sum()),0,1)
            gap=min(gap,float(np.linalg.norm(corners-a-t[:,None]*delta,axis=1).min()))
            for point in [a,b]:gap=min(gap,float(np.linalg.norm(point-np.clip(point,[x0,y0],[x1,y1]))))
        widths=np.linalg.norm(np.diff(world,axis=1),axis=2).sum(1);heights=np.linalg.norm(np.diff(world,axis=0),axis=2).sum(0)
        if p['rotation']:widths,heights=heights,widths
        result[design]={'continuous_uv_samples':int(counts.size),'uncovered_samples':int((counts==0).sum()),'multiply_covered_samples':int((counts>1).sum()),'front_normal_y_range':[min(normals),max(normals)],'min_uv_seam_distance_px':gap,'width_m':float(widths.mean()),'height_m':float(heights.mean()),'physical_aspect':float(widths.mean()/heights.mean()),'world_xyz_min':world.min((0,1)).tolist(),'world_xyz_max':world.max((0,1)).tolist()}
        assert gap>=2,(name,design,gap)
    (REV/(name+'_geometry.json')).write_text(json.dumps(result,indent=2))

def child(stage,name):
    import bpy
    if stage=='inspect':diagnostic(name)
    elif stage=='geometry':
        geometry(name)
    elif stage=='render':
        render(name)
    elif stage=='qa':
        bpy.ops.wm.open_mainfile(filepath=str(ROOT/(name+'.blend')))
        from render_sportswear import reset
        reset(bpy.data.objects[name])
        sys.path.insert(0,'/home/hsn548/.claude/plugins/cache/blender-agent-skills/blender-agent-skills/1.1.0/skills/blender-asset-qa/scripts')
        import qa_check
        qa={d:qa_check.run(objects=[name+'_Body',name+'_Outfit_'+d],profile='game') for d in ['Sport1','Sport2','Sport3']}
        (REV/(name+'_qa.json')).write_text(json.dumps(qa,indent=2))
    else:raise ValueError(stage)

def snapshot(names):
    import shutil
    folder=ROOT/'work/char006_inputs';folder.mkdir(parents=True,exist_ok=True)
    manifest={}
    for name in names:
        files=[ROOT/(name+'.blend')]+[ROOT/'export'/name/(name+suffix) for suffix in ['.fbx','_Atlas.png','_Outfits.png','_OutfitsMask.png']]
        for path in files:manifest[str(path.relative_to(ROOT.parents[1]))]=hashlib.sha256(path.read_bytes()).hexdigest()
        dest=folder/(name+'_OutfitsMask.png')
        if not dest.exists():shutil.copy2(files[-1],dest)
    dest=folder/'sha256_before.json'
    if not dest.exists():dest.write_text(json.dumps(manifest,indent=2)+'\n')

def audit(names,published=False):
    import numpy as np
    from PIL import Image,ImageDraw,ImageFont
    report={'state':'published' if published else 'candidate; export masks unchanged; awaiting UV-aspect decision','bodies':{}}
    sha=lambda a:hashlib.sha256(a.tobytes()).hexdigest()
    for name in names:
        src=np.array(Image.open(ROOT/'work/char006_inputs'/(name+'_OutfitsMask.png')));out=np.array(Image.open(REV/(name+'_OutfitsMask.png')))
        plan=json.loads((REV/(name+'_plan.json')).read_text());geometry=json.loads((REV/(name+'_geometry.json')).read_text());b=out[::-1,:,2]>0;expected=np.zeros_like(b)
        designs={}
        for design,p in plan.items():
            x0,y0,x1,y1=p['pixels_bottom_origin'];expected[y0:y1,x0:x1]=True
            designs[design]={**p,**geometry[design],'B_pixels':int(b[y0:y1,x0:x1].sum())}
        assert np.array_equal(expected,b)
        assert np.array_equal(src[:,:,:2],out[:,:,:2])
        assert not np.any((out[:,:,2]>0)&((out[:,:,0]!=255)|(out[:,:,1]!=0)))
        assert not b[:512,:512].any()
        report['bodies'][name]={'texture':[1024,1024],'R_before_sha256':sha(src[:,:,0]),'R_after_sha256':sha(out[:,:,0]),'G_before_sha256':sha(src[:,:,1]),'G_after_sha256':sha(out[:,:,1]),'R_changed_pixels':int((src[:,:,0]!=out[:,:,0]).sum()),'G_changed_pixels':int((src[:,:,1]!=out[:,:,1]).sum()),'B_intersection_G_pixels':int(((out[:,:,2]>0)&(out[:,:,1]>0)).sum()),'B_outside_R_pixels':int(((out[:,:,2]>0)&(out[:,:,0]!=255)).sum()),'Street_B_pixels':int(b[:512,:512].sum()),'B_total_pixels':int(b.sum()),'mask_file_bytes':(REV/(name+'_OutfitsMask.png')).stat().st_size,'designs':designs}
    baseline=json.loads((ROOT/'work/char006_inputs/sha256_before.json').read_text());report['source_file_hashes']={}
    for path,before in baseline.items():
        after=hashlib.sha256((ROOT.parents[1]/path).read_bytes()).hexdigest()
        report['source_file_hashes'][path]={'before':before,'after':after,'unchanged':before==after}
        if not published or not path.endswith('_OutfitsMask.png'):assert before==after,path
    (REV/'validation.json').write_text(json.dumps(report,indent=2)+'\n')
    font=ImageFont.load_default(size=20)
    for pose in ['idle','rally']:
        sheet=Image.new('RGB',(1800,680*len(names)),(36,40,44));draw=ImageDraw.Draw(sheet)
        for row,name in enumerate(names):
            for col,design in enumerate(['Sport1','Sport2','Sport3']):
                sheet.paste(Image.open(REV/(name+'_'+design+'_'+pose+'.png')).convert('RGB'),(col*600,row*680+40))
                draw.text((col*600+15,row*680+8),name+' / '+design+' / '+pose,font=font,fill='white')
        sheet.save(REV/(pose+'_contact_sheet.png'))
    return report

def publish(names,allowed):
    if not allowed:raise RuntimeError('Publishing requires an explicitly approved UV-aspect exception: --allow-uv-aspect-exception')
    import shutil
    audit(names)
    for name in names:
        dest=ROOT/'export'/name
        for suffix in ['_OutfitsMask.png','_PrintRects.json']:shutil.copyfile(REV/(name+suffix),dest/(name+suffix))
    audit(names,published=True)

def driver(stage,names):
    import subprocess,time,fcntl
    lock=(REV/'.blender.lock').open('w');fcntl.flock(lock,fcntl.LOCK_EX)
    blender='/media/hsn548/F2BAA4BCBAA47F2B/AI_Tools/Blender/blender-5.2.3-linux-x64/blender'
    for name in names:
        start=time.monotonic()
        with (REV/(name+'_'+stage+'.log')).open('w') as stream:
            proc=subprocess.Popen([blender,'-b','-t','2','--python-exit-code','1','-P',str(Path(__file__).resolve()),'--','--child',stage,'--name',name],stdout=stream,stderr=subprocess.STDOUT)
            try:code=proc.wait(timeout=600)
            except BaseException:
                proc.kill();proc.wait();raise
        record={'name':name,'stage':stage,'pid':proc.pid,'exit_code':code,'seconds':round(time.monotonic()-start,2)}
        with (REV/'process_exits.jsonl').open('a') as f:f.write(json.dumps(record)+'\n')
        print(record,flush=True)
        if code:raise RuntimeError('See '+str(REV/(name+'_'+stage+'.log')))

if __name__=='__main__':
    sys.path.insert(0,str(Path(__file__).resolve().parent))
    p=argparse.ArgumentParser();p.add_argument('--name',default='Member_B');p.add_argument('--names',nargs='+',default=NAMES);p.add_argument('--stage',default='candidate',choices=['candidate','inspect','plan','prepare','geometry','qa','render','audit','publish']);p.add_argument('--child');p.add_argument('--allow-uv-aspect-exception',action='store_true');a=p.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else None)
    if a.child:
        try:child(a.child,a.name);sys.stdout.flush();sys.stderr.flush();os._exit(0)
        except BaseException:
            import traceback
            traceback.print_exc();sys.stdout.flush();sys.stderr.flush();os._exit(1)
    else:
        if a.stage in ['plan','prepare']:
            import numpy as np
            from PIL import Image
            for name in a.names:
                if a.stage=='plan':plan(name)
                else:prepare(name)
        elif a.stage=='candidate':
            snapshot(a.names);driver('inspect',a.names)
            for name in a.names:plan(name);prepare(name)
            for stage in ['geometry','qa','render']:driver(stage,a.names)
            audit(a.names)
        elif a.stage=='audit':audit(a.names)
        elif a.stage=='publish':publish(a.names,a.allow_uv_aspect_exception)
        else:driver(a.stage,a.names)
