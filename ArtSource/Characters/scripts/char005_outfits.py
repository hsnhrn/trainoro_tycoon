"""Expand CHAR-004 outputs; one character per Blender process, no hand edits.
Input snapshots: work/char005_inputs (regenerate with build_character.py and original specs).
blender -b -t 2 --python-exit-code 1 -P this.py -- --name Member_B [--stage build|review|verify]
"""
import sys,os,json,math,importlib.util,shutil
from pathlib import Path
import bpy,bmesh,numpy as np
from mathutils import Vector,Matrix
from mathutils.bvhtree import BVHTree
sys.path.insert(0,str(Path(__file__).resolve().parent))
from build_character import write_png,activate,HELPERS,export_part
from make_sportswear import transfer_weights,add_collar,remove_coplanar_internals
from render_sportswear import read_png,reset,setup,shot
from cloth_hair_fixes import GarmentSurface,GarmentVolume
from check_cloth_hair import pose_ual,forehand_frames
ROOT=Path(__file__).resolve().parents[1];REV=ROOT/'review/char005';REV.mkdir(exist_ok=True)
SPEC=json.loads((ROOT/'specs/char005_outfits.json').read_text())

def subset(source,name,keep):
    obj=source.copy();obj.data=source.data.copy();bpy.context.collection.objects.link(obj);obj.name=obj.data.name=name
    bm=bmesh.new();bm.from_mesh(obj.data);bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm,geom=[f for f in bm.faces if f.index not in keep],context='FACES')
    bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS')
    bm.to_mesh(obj.data);bm.free();return obj

def classify(obj):
    uv=obj.data.uv_layers.active;top=set();bottom=set();skin=set()
    for f in obj.data.polygons:
        p=sum((uv.data[i].uv for i in f.loop_indices),Vector((0,0)))/len(f.vertices)
        if p.x>.5 and p.y>.5:top.add(f.index)
        elif p.x>.5 and p.y<.25:bottom.add(f.index)
        elif p.x<.5 and p.y>.5:skin.add(f.index)
    return top,bottom,skin

def material(name,path):
    m=bpy.data.materials.new(name);m.use_nodes=True;t=m.node_tree.nodes.new('ShaderNodeTexImage');t.image=bpy.data.images.load(str(path),check_existing=False)
    b=m.node_tree.nodes.get('Principled BSDF');m.node_tree.links.new(t.outputs['Color'],b.inputs['Base Color']);m.node_tree.links.new(t.outputs['Alpha'],b.inputs['Alpha']);b.inputs['Roughness'].default_value=.84
    return m

def skeleton(rig):return {b.name:b.parent.name if b.parent else None for b in rig.data.bones}

def join(a,b):
    activate(a);b.select_set(True);bpy.ops.object.join();return a

def hide_common(body,base,clothids):
    # All four tops have identical coverage and all bottoms cover the classic shorts.
    base.data.calc_loop_triangles();faces=[tuple(t.vertices) for t in base.data.loop_triangles if t.polygon_index in clothids]
    coords=[v.co.copy() for v in base.data.vertices];surf=GarmentSurface(coords,faces);volume=GarmentVolume(coords,faces)
    bm=bmesh.new();bm.from_mesh(body.data);uv=bm.loops.layers.uv.active;inside={};remove=[]
    for f in bm.faces:
        p=sum((l[uv].uv for l in f.loops),Vector((0,0)))/len(f.verts)
        if not (p.x<.5 and p.y>.5):continue
        center=f.calc_center_median()
        if not surf.covered(center,margin=.006):continue
        for v in f.verts:
            if v not in inside:inside[v]=surf.tree.find_nearest(v.co)[3]<.001 or volume.contains(v.co)
        if all(inside[v] for v in f.verts):remove.append(f)
    count=len(remove);bmesh.ops.delete(bm,geom=remove,context='FACES');bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS');bm.to_mesh(body.data);bm.free();return count

def trouser_legs(body,rig,h,budget):
    """Original closed-loop tailoring: two 18-ring cloth legs under the fitted yoke.
    Uses the retained skin's envelope and bone weights, without anatomical foot holes.
    """
    uv=body.data.uv_layers.active;ids=set()
    for f in body.data.polygons:
        p=sum((uv.data[i].uv for i in f.loop_indices),Vector((0,0)))/len(f.vertices)
        if p.x<.5 and p.y>.5 and max(body.data.vertices[i].co.z for i in f.vertices)<h*.49:ids.update(f.vertices)
    source=[body.data.vertices[i] for i in ids];coords=np.array([v.co[:] for v in source])
    rings=SPEC['leg_rings'];segments=max(8,min(16,budget//(4*(rings-1))));verts=[];faces=[];weights=[];uvcoords=[]
    for side,sgn in [('l',1),('r',-1)]:
        pts=[rig.data.bones[n+'_'+side].head_local.copy() for n in ['foot','calf','thigh']];pts.sort(key=lambda p:p.z)
        skin=coords[coords[:,0]*sgn>0]
        for row,z in enumerate(np.linspace(h*SPEC['leg_bottom_fraction'],h*SPEC['leg_top_fraction'],rings)):
            a,b=(pts[0],pts[1]) if z<pts[1].z else (pts[1],pts[2]);t=(z-a.z)/(b.z-a.z);center=a.lerp(b,t);center.z=z
            nearby=skin[abs(skin[:,2]-z)<h*.04]
            for j in range(segments):
                angle=j*2*math.pi/segments;direction=np.array([math.cos(angle),math.sin(angle)]);radius=.045 if z<h*.22 else .075
                if len(nearby):
                    delta=nearby[:,:2]-np.array(center[:2]);rr=np.linalg.norm(delta,axis=1);dot=delta@direction/(rr+1e-8);r=rr[dot>.80]
                    if len(r):radius=max(radius,float(r.max()))
                radius+=SPEC['leg_clearance_m']
                taper=min(1,max(0,(z/h-.40)/.065));taper=taper*taper*(3-2*taper)
                radius*=1-.2*taper
                point=Vector((center.x+radius*direction[0],center.y+radius*direction[1],z));verts.append(point)
                nearest=int(np.argmin(((coords-np.array(point[:]))**2).sum(1)));sv=source[nearest];weights.append({body.vertex_groups[g.group].name:g.weight for g in sv.groups})
                uvcoords.append(((516+((j/segments)*.47+(0 if sgn<0 else .52))*504)/1024,(4+(row/(rings-1)*.68+.01)*248)/1024))
        offset=(0 if sgn==1 else rings*segments)
        for row in range(rings-1):
            for j in range(segments):
                a=offset+row*segments+j;b=offset+row*segments+(j+1)%segments;c=b+segments;d=a+segments
                faces.extend([(a,b,c),(a,c,d)])
    for iteration in range(3):
        previous=[p.copy() for p in verts]
        for sideindex in range(2):
            for row in range(1,rings-2):
                for j in range(segments):
                    i=sideindex*rings*segments+row*segments+j
                    avg=(previous[i-segments]+previous[i+segments])*.5
                    # Blend radius peaks into adjoining rings, keeping each current radial clearance.
                    sign=1 if sideindex==0 else -1;cx=sign*.12
                    if abs(avg.x-cx)>abs(previous[i].x-cx):verts[i].x=(previous[i].x+avg.x)*.5
                    if abs(avg.y)>abs(previous[i].y):verts[i].y=(previous[i].y+avg.y)*.5
    # Original trouser crotch gusset closes the yoke/leg junction. Blended thigh
    # weights let it fold forward when sitting, while its waist stays with the pelvis.
    offset=len(verts);spec=[(.40,.045,.07),(.43,.055,.10),(.47,.05,.10),(.52,.05,.10)]
    for row,(height,rx,ry) in enumerate(spec):
        t=row/(len(spec)-1);pelvis=.2+.8*t
        for j in range(8):
            angle=j*2*math.pi/8;point=Vector((rx*math.cos(angle),ry*math.sin(angle),height*h));verts.append(point)
            if row<2 and any(body.name.startswith(n) for n in SPEC['gusset_skin_weight_bodies']):
                nearest=int(np.argmin(((coords-np.array(point[:]))**2).sum(1)));sv=source[nearest]
                weights.append({body.vertex_groups[g.group].name:g.weight for g in sv.groups})
            else:weights.append({'pelvis':pelvis,'thigh_l':(1-pelvis)/2,'thigh_r':(1-pelvis)/2})
            uvcoords.append(((516+(.15+j/8*.15)*504)/1024,(4+(.15+row*.07)*248)/1024))
    for row in range(3):
        for j in range(8):
            a=offset+row*8+j;b=offset+row*8+(j+1)%8;c=b+8;d=a+8;faces.extend([(a,b,c),(a,c,d)])
    for row in [0,3]:
        center=len(verts);verts.append(Vector((0,0,spec[row][0]*h)));weights.append({'pelvis':1} if row else {'pelvis':.2,'thigh_l':.4,'thigh_r':.4});uvcoords.append((.7,.1))
        for j in range(8):faces.append((center,offset+row*8+j,offset+row*8+(j+1)%8))
    me=bpy.data.meshes.new('TailoredStreetLegs');me.from_pydata(verts,[],faces);me.update();ob=bpy.data.objects.new(me.name,me);bpy.context.collection.objects.link(ob);ob.parent=rig;ob.matrix_world=body.matrix_world.copy()
    groups={n:ob.vertex_groups.new(name=n) for n in rig.data.bones.keys()}
    for i,ww in enumerate(weights):
        for n,w in ww.items():groups[n].add([i],w,'REPLACE')
    uv=me.uv_layers.new(name='SourceUV')
    for f in me.polygons:
        for li in f.loop_indices:uv.data[li].uv=uvcoords[me.loops[li].vertex_index]
        # Unwrap the closing seam into a narrow dedicated chart rather than across the leg.
        points=[uv.data[li].uv for li in f.loop_indices]
        if max(p.x for p in points)-min(p.x for p in points)>.15:
            for li in f.loop_indices:
                vid=me.loops[li].vertex_index;uv.data[li].uv.x=(516+(.49+(vid%segments)/(segments-1)*.015)*504)/1024
    bm=bmesh.new();bm.from_mesh(me);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(me);bm.free()
    for f in me.polygons:f.use_smooth=True
    return ob

def build(name):
    (ROOT/'export'/name).mkdir(parents=True,exist_ok=True)
    shutil.copyfile(ROOT/'work/char005_inputs'/(name+'_Atlas.png'),ROOT/'export'/name/(name+'_Atlas.png'))
    bpy.ops.wm.open_mainfile(filepath=str(ROOT/'work/char005_inputs'/(name+'.blend')))
    rig=bpy.data.objects[name];base=bpy.data.objects[name+'_Mesh'];reset(rig);rig.data.pose_position='REST'
    old=skeleton(rig);settings=json.loads((ROOT/'specs'/(name+'.json')).read_text());h=base.dimensions.z;neck=rig.data.bones['neck_01'].head_local.z
    top,bottom,skin=classify(base)
    body=subset(base,name+'_Body',set(range(len(base.data.polygons)))-top-bottom)
    hidden=hide_common(body,base,top|bottom)
    suits=[]
    semantic=[bpy.data.materials.new('TemporaryBottom'),bpy.data.materials.new('TemporaryTop')]
    for k in range(4):
        suffix=['Street','Sport1','Sport2','Sport3'][k];ob=subset(base,name+'_Outfit_'+suffix,top|bottom)
        ob.data.materials.clear()
        for m in semantic:ob.data.materials.append(m)
        for f in ob.data.polygons:
            p=sum((ob.data.uv_layers.active.data[i].uv for i in f.loop_indices),Vector((0,0)))/len(f.vertices);f.material_index=int(p.y>.5)
        # Preserve UV before layout; raster uses source coordinates and original UVs.
        ob.data.uv_layers.active.name='SourceUV'
        if k==0 and settings['outfit']['bottom']=='shorts':
            # Retain the proven shirt and upper trouser fit; add original tailored lower legs.
            # Preserve the complete fitted shorts as the upper trouser yoke.
            # Two tailored lower legs extend under its cuffs, avoiding new seam weights.
            for f in ob.data.polygons:
                if f.material_index==0:
                    for i in f.loop_indices:
                        uv=ob.data.uv_layers.active.data[i].uv
                        uv.y=(4+(.75+(uv.y*1024-4)/248*.25)*248)/1024
            # Original ring-based tailoring uses the retained skin envelope and weights.
            budget=min(SPEC['leg_max_triangles'],9900-len(body.data.polygons)-len(ob.data.polygons))
            pants=trouser_legs(body,rig,h,budget)
            pants.data.materials.clear()
            for m in ob.data.materials:pants.data.materials.append(m)
            ob=join(ob,pants);ob.name=ob.data.name=name+'_Outfit_Street'
            for mod in list(ob.modifiers):ob.modifiers.remove(mod)
            arm=ob.modifiers.new('Armature','ARMATURE');arm.object=rig
            if name in SPEC['inner_thigh_patch_bodies']:
                skin_uv=body.data.uv_layers.active;ids=set()
                for f in body.data.polygons:
                    p=sum((skin_uv.data[i].uv for i in f.loop_indices),Vector((0,0)))/len(f.vertices)
                    center=f.center
                    if p.x<.5 and p.y>.5:
                        center_region=abs(center.x)<.12 and h*.385<center.z<h*.46
                        seam_region=any(abs(body.data.vertices[j].co.x)<.035 and abs(body.data.vertices[j].co.y)<.06 and h*.40<body.data.vertices[j].co.z<h*.425 for j in f.vertices)
                        if center_region or seam_region:ids.add(f.index)
                patch=subset(body,'InnerThighFabric',ids)
                for v in patch.data.vertices:
                    side='l' if v.co.x>0 else 'r';a=rig.data.bones['thigh_'+side].head_local;b=rig.data.bones['calf_'+side].head_local
                    t=(v.co.z-a.z)/(b.z-a.z);axis=a.lerp(b,t);direction=Vector((v.co.x-axis.x,v.co.y-axis.y,-.035)).normalized()
                    v.co+=direction*.015
                for layer in list(patch.data.uv_layers):patch.data.uv_layers.remove(layer)
                uv=patch.data.uv_layers.new(name='SourceUV')
                for f in patch.data.polygons:
                    f.material_index=0
                    for li in f.loop_indices:
                        v=patch.data.vertices[patch.data.loops[li].vertex_index].co
                        uv.data[li].uv=(.65+v.x*.2,.04+v.y*.2+(v.z-h*.385)*.3)
                    a,b,c=[uv.data[li].uv for li in f.loop_indices]
                    if abs((b-a).cross(c-a))<1e-10:
                        for li,co in zip(f.loop_indices,[(.66,.08),(.663,.08),(.66,.083)]):uv.data[li].uv=co
                patch.data.materials.clear()
                for m in ob.data.materials:patch.data.materials.append(m)
                ob=join(ob,patch)
                calibration=SPEC['reinforcement'][name];target=Vector(calibration['center']);sv=min(body.data.vertices,key=lambda v:(v.co-target).length_squared);radius=calibration['radius_m']
                coords=[sv.co+Vector(axis)*radius for axis in [(1,0,0),(-1,0,0),(0,1,0),(0,-1,0),(0,0,1),(0,0,-1)]]
                faces=[(4,0,2),(4,2,1),(4,1,3),(4,3,0),(5,2,0),(5,1,2),(5,3,1),(5,0,3)]
                me=bpy.data.meshes.new('InnerSeamReinforcement');me.from_pydata(coords,[],faces);me.update();rein=bpy.data.objects.new(me.name,me);bpy.context.collection.objects.link(rein);rein.parent=rig;rein.matrix_world=body.matrix_world.copy()
                for g in sv.groups:rein.vertex_groups.new(name=body.vertex_groups[g.group].name).add(list(range(6)),g.weight,'REPLACE')
                uv=me.uv_layers.new(name='SourceUV')
                for f in me.polygons:
                    f.use_smooth=True
                    for li,co in zip(f.loop_indices,[(.66,.08),(.663,.08),(.66,.083)]):uv.data[li].uv=co
                for m in ob.data.materials:me.materials.append(m)
                ob=join(ob,rein)
        if k==2:
            # add_collar needs two material slots but these indices are semantic only.
            if len(ob.data.materials)<2:ob.data.materials.append(ob.data.materials[0])
            # Existing material indices may be 1 even when only one slot existed.
            before=len(ob.data.vertices)
            add_collar(ob,rig)
            for v in list(ob.data.vertices)[before:]:v.co.y-=.012
            # Collar helper uses original source coordinates; assign into shirt's source square.
            uv=ob.data.uv_layers.active
            for f in ob.data.polygons:
                if len(f.vertices)==4:
                    for i in f.loop_indices:uv.data[i].uv=(.51+uv.data[i].uv.x*.48,.51+uv.data[i].uv.y*.48)
        activate(ob);mod=ob.modifiers.new('Triangles','TRIANGULATE');bpy.ops.object.modifier_apply(modifier=mod.name)
        remove_coplanar_internals(ob)
        bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL',limit=4);bpy.ops.object.vertex_group_normalize_all(lock_active=False)
        suits.append(ob)
    atlas,mask=paint(name,suits,h,neck)
    path=ROOT/'export'/name;write_png(path/(name+'_Outfits.png'),atlas);write_png(path/(name+'_OutfitsMask.png'),mask)
    mat=material('Outfits',path/(name+'_Outfits.png'))
    for k,ob in enumerate(suits):
        ob.data.materials.clear();ob.data.materials.append(mat)
        for f in ob.data.polygons:f.material_index=0
        ob.data.uv_layers.remove(ob.data.uv_layers['SourceUV']);ob.data.uv_layers.active.name='Atlas';ob.data.uv_layers.active.active_render=True
        ob.hide_render=k!=1;ob.hide_set(k!=1)
    body.data.materials.clear();body.data.materials.append(material(name+'_Body',ROOT/'export'/name/(name+'_Atlas.png')))
    for f in body.data.polygons:f.material_index=0
    for o in list(bpy.data.objects):
        if o not in [rig,body,*suits]:bpy.data.objects.remove(o,do_unlink=True)
    bpy.data.orphans_purge(do_recursive=True);rig.data.pose_position='POSE';reset(rig)
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/(name+'.blend')),compress=True)
    spec=importlib.util.spec_from_file_location('char005_export',HELPERS/'blender-export-pipelines/scripts/export_asset.py');exporter=importlib.util.module_from_spec(spec);spec.loader.exec_module(exporter)
    # FBX must contain all four choices, even though only Sport1 is visible in the blend.
    for o in suits:o.hide_set(False);o.hide_render=False
    ex=exporter.run(preset='unity_skeletal',objects=[rig.name],out=str(path/(name+'.fbx')),no_anim=True);assert ex['ok'],ex
    report={'name':name,'body_triangles':len(body.data.polygons),'outfits':{o.name:len(o.data.polygons) for o in suits},'bones':old,'bone_differences':[],'max_weights':max(len(v.groups) for o in [body,*suits] for v in o.data.vertices),'materials':2,'texture_sizes':[1024,1024],'extra_common_hidden_faces_removed':hidden,'dimensions_m':list(body.dimensions),'export':ex}
    assert skeleton(rig)==old
    assert max(report['outfits'].values())<=4000 and report['body_triangles']+max(report['outfits'].values())<=10000,report
    (REV/(name+'_build.json')).write_text(json.dumps(report,indent=2));return report

def paint(name,suits,h,neck):
    # 4 separate 512² quadrants: padded upper 504x328 + lower 504x160.
    old=read_png(ROOT/'work/char005_inputs'/(name+'_Atlas.png'))
    atlas=np.zeros((1024,1024,4),np.uint8);atlas[:,:,3]=255;mask=np.zeros((1024,1024,3),np.uint8)
    for k,ob in enumerate(suits):
        ox=(k%2)*512;oy=(k//2)*512;uv=ob.data.uv_layers.active;dst=ob.data.uv_layers.new(name='Atlas');ob.data.uv_layers.active=dst
        for f in ob.data.polygons:
            upper=f.material_index==1
            for i in f.loop_indices:
                p=uv.data[i].uv
                u=(p.x*1024-516)/504;v=(p.y*1024-(516 if upper else 4))/(504 if upper else 248)
                dst.data[i].uv=((ox+4+u*504)/1024,(oy+(180 if upper else 4)+v*(328 if upper else 160))/1024)
        ob.data.calc_loop_triangles();coverage=np.zeros((1024,1024),bool)
        for t in ob.data.loop_triangles:
            pts=np.array([dst.data[i].uv[:] for i in t.loops])*[1024,-1024]+[0,1024];a,b,c=pts
            lo=np.floor(pts.min(0)).astype(int).clip(0,1023);hi=np.ceil(pts.max(0)).astype(int).clip(0,1023);x0,y0=lo;x1,y1=hi
            den=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1])
            if abs(den)<1e-10:continue
            yy,xx=np.mgrid[y0:y1+1,x0:x1+1];u=((b[1]-c[1])*(xx+.5-c[0])+(c[0]-b[0])*(yy+.5-c[1]))/den;v=((c[1]-a[1])*(xx+.5-c[0])+(a[0]-c[0])*(yy+.5-c[1]))/den;w=1-u-v;inside=(u>=0)&(v>=0)&(w>=0)
            co=np.array([ob.data.vertices[i].co[:] for i in t.vertices]);pos=u[:,:,None]*co[0]+v[:,:,None]*co[1]+w[:,:,None]*co[2];x,y,z=pos.transpose(2,0,1)
            upper=t.material_index==1;src=np.array([uv.data[i].uv[:] for i in t.loops]);sample=u[:,:,None]*src[0]+v[:,:,None]*src[1]+w[:,:,None]*src[2];sx=(sample[:,:,0]*1024).astype(int).clip(0,1023);sy=((1-sample[:,:,1])*1024).astype(int).clip(0,1023)
            rgb=old[sy,sx,:3].astype(float);m=np.zeros((*u.shape,3),np.uint8)
            if k==0:
                col=SPEC['street'][name]['top' if upper else 'bottom'];knit=1+.025*np.sin(xx*2.7)*np.sin(yy*2.1)+.035*np.sin(z*115+x*31)
                folds=1-.10*np.exp(-((z-h*.56)/.018)**2)-.07*np.cos(x*95+z*13)**10
                rgb=np.array(col)[None,None,:]*knit[:,:,None]*folds[:,:,None]
                # Double stitching at waistband, pocket seams and trouser outside leg.
                seam=((abs(abs(x)-.19)<.0025)&(z<h*.55))|((abs(z-h*.56)<.003)&(abs(x)<.23))
                if not upper:rgb[seam]*=1.35
            elif upper:
                # Existing baked light/dark fabric plus knit and restrained seam relief.
                value=rgb.max(2)
                if k==2:value=np.where(value<100,190+np.sin(xx*1.3)*np.sin(yy*1.5),value)
                rgb=np.repeat(value[:,:,None],3,2);m[:,:,0]=255
                if k==2:
                    second=((abs(x)>.16)&(abs(y)<.055)) | (z>neck-.065) | ((abs(x)<.13)&(z>neck-.10)&(y<-.055))
                    m[second]=[0,255,0]
                if k==3:
                    second=((abs(x)>.16)&(z>neck-.22)) | ((z>neck-.25)&(z<neck-.21))
                    m[second]=[0,255,0]
            atlas[y0:y1+1,x0:x1+1,:3][inside]=np.uint8(np.clip(rgb,0,255))[inside];mask[y0:y1+1,x0:x1+1][inside]=m[inside];coverage[y0:y1+1,x0:x1+1]|=inside
        # Grow albedo and mask identically, restricted to this outfit quadrant.
        for step in range(SPEC['padding_px']):
            valid=coverage.copy()
            for dy,dx in [(1,0),(-1,0),(0,1),(0,-1)]:
                src=np.roll(valid,(dy,dx),(0,1));sel=src&~coverage
                xx0=ox;yy0=1024-oy-512;region=np.zeros_like(sel);region[yy0:yy0+512,xx0:xx0+512]=True;sel&=region
                atlas[sel]=np.roll(atlas,(dy,dx),(0,1))[sel];mask[sel]=np.roll(mask,(dy,dx),(0,1))[sel];coverage|=sel
    return atlas,mask

if __name__=='__main__':
    import argparse,traceback
    p=argparse.ArgumentParser();p.add_argument('--name',required=True);p.add_argument('--stage',default='build');a=p.parse_args(sys.argv[sys.argv.index('--')+1:])
    try:
        if a.stage=='build':r=build(a.name)
        else:
            from char005_review import run
            r=run(a.name,a.stage)
        print(json.dumps(r));sys.stdout.flush();sys.stderr.flush();os._exit(0)
    except Exception:traceback.print_exc();sys.stdout.flush();sys.stderr.flush();os._exit(1)
