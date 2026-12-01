"""Street-only rebuild from accepted CHAR-005 snapshots; all sport data stays immutable."""
import bpy,bmesh,numpy as np,sys,os,json,math,hashlib,importlib.util,shutil
from pathlib import Path
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
sys.path.insert(0,str(Path(__file__).resolve().parent))
from char005_outfits import ROOT,HELPERS,activate,subset,join,classify,read_png,write_png,reset,skeleton
from make_sportswear import transfer_weights,remove_coplanar_internals
BASE=ROOT/'work/char005_rework_inputs';REV=ROOT/'review/char005'
FIT=json.loads((ROOT/'specs/char005_street_rework.json').read_text())

def load_body(file,label):
    with bpy.data.libraries.load(str(file),link=False) as (src,dst):dst.objects=['Human']
    ob=dst.objects[0];bpy.context.collection.objects.link(ob);ob.name=label;ob.hide_set(False);activate(ob)
    if ob.data.shape_keys:bpy.ops.object.shape_key_remove(all=True,apply_mix=True)
    for mod in list(ob.modifiers):ob.modifiers.remove(mod)
    ob.data.calc_loop_triangles();g=ob.vertex_groups['body'].index;ids={v.index for v in ob.data.vertices if any(i.group==g and i.weight>.5 for i in v.groups)}
    points=[v.co.copy() for v in ob.data.vertices];faces=[tuple(t.vertices) for t in ob.data.loop_triangles if all(i in ids for i in t.vertices)]
    return ob,points,faces

def template(file,name,label,which):
    src,coords,faces=load_body(file,label+'Skin')
    with bpy.data.libraries.load(str(file),link=False) as (a,b):b.objects=[name+'_Mesh']
    ob=b.objects[0];bpy.context.collection.objects.link(ob);ob.name=label;ob.hide_set(False)
    top,bottom,_=classify(ob);copy=subset(ob,label+'Part',top if which=='top' else bottom);bpy.data.objects.remove(ob,do_unlink=True)
    for m in list(copy.modifiers):copy.modifiers.remove(m)
    return copy,src,coords,faces

def fingerprint(ob):
    me=ob.data
    data={'co':[list(v.co) for v in me.vertices],'faces':[list(f.vertices) for f in me.polygons],'uv':[[list(x.uv) for x in l.data] for l in me.uv_layers],'weights':[[(ob.vertex_groups[g.group].name,g.weight) for g in v.groups] for v in me.vertices],'materials':[m.name for m in me.materials]}
    return hashlib.sha256(json.dumps(data,sort_keys=True).encode()).hexdigest()

def warp(ob,src,sc,sf,target,tc,kind):
    tree=BVHTree.FromPolygons(sc,sf,all_triangles=True)
    for v in ob.data.vertices:
        q,n,i,d=tree.find_nearest(v.co);a,b,c=[sc[j] for j in sf[i]];e0=b-a;e1=c-a;ep=q-a;den=e0.dot(e0)*e1.dot(e1)-e0.dot(e1)**2
        vb=(e1.dot(e1)*ep.dot(e0)-e0.dot(e1)*ep.dot(e1))/den if abs(den)>1e-12 else 0;vc=(e0.dot(e0)*ep.dot(e1)-e0.dot(e1)*ep.dot(e0))/den if abs(den)>1e-12 else 0;weights=[1-vb-vc,vb,vc]
        dest=[tc[j] for j in sf[i]];point=sum((p*w for p,w in zip(dest,weights)),Vector());normal=(dest[1]-dest[0]).cross(dest[2]-dest[0]).normalized()
        ease=max(.01,min(.035,(v.co-q).dot(n)))
        if kind=='pants':
            h=max(p.z for p in tc);ease=.025 if point.z>h*.33 else (.015 if point.z>h*.17 else .012)
            if point.z>h*.50:ease=.018-.030*min(1,max(0,(point.z/h-.50)/.055))
        else:ease=.018 if abs(point.x)>.23 else .035
        delta=v.co-q;tangent=delta-n*delta.dot(n);rotation=n.rotation_difference(normal)
        v.co=point+normal*(ease+.3*max(0,delta.dot(n)))+rotation@tangent
    ob.data.update()

def write_atlas(name,ob,sem,h,neck,jacket):
    old=read_png(BASE/(name+'_Outfits.png'));arr=old.copy();arr[512:1024,:512,:3]=0;arr[512:1024,:512,3]=255
    uv=ob.data.uv_layers.active;cov=np.zeros((1024,1024),bool);ob.data.calc_loop_triangles()
    palettes=json.loads((ROOT/'specs/char005_outfits.json').read_text())['street'][name]
    for t in ob.data.loop_triangles:
        pts=np.array([uv.data[i].uv[:] for i in t.loops])*[1024,-1024]+[0,1024];a,b,c=pts;lo=np.floor(pts.min(0)).astype(int).clip(0,1023);hi=np.ceil(pts.max(0)).astype(int).clip(0,1023);x0,y0=lo;x1,y1=hi;den=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1])
        if abs(den)<1e-9:continue
        yy,xx=np.mgrid[y0:y1+1,x0:x1+1];u=((b[1]-c[1])*(xx+.5-c[0])+(c[0]-b[0])*(yy+.5-c[1]))/den;v=((c[1]-a[1])*(xx+.5-c[0])+(a[0]-c[0])*(yy+.5-c[1]))/den;w=1-u-v;inside=(u>=0)&(v>=0)&(w>=0)
        co=np.array([ob.data.vertices[i].co[:] for i in t.vertices]);p=u[:,:,None]*co[0]+v[:,:,None]*co[1]+w[:,:,None]*co[2];x,y,z=p.transpose(2,0,1);part=sem.data[t.polygon_index].value;top=part>0
        color=np.array(palettes['top' if top else 'bottom']);grain=1+.016*np.sin(xx*2)*np.sin(yy*1.6);shade=1-.05*np.sin(z*65+x*12)**8
        rgb=color[None,None,:]*grain[:,:,None]*shade[:,:,None]
        if part==3:rgb[:]=np.array(palettes['top'])*.8
        if top:
            if jacket:
                zipline=(abs(x)<.005)&(y<-.04);rgb[zipline]=[54,52,48]
                # Restrained zipper teeth; no text or branding.
                rgb[zipline&(np.sin(z*480)>.4)]=[151,151,143]
            else:
                rib=((z<h*.565)&(abs(x)<.24))|((abs(x)>.3)&(z<h*.66))|((abs(x)<.13)&(z>neck-.03));rgb[rib]*=.79
        arr[y0:y1+1,x0:x1+1,:3][inside]=np.uint8(np.clip(rgb,0,255))[inside];cov[y0:y1+1,x0:x1+1]|=inside
    # Paint the complete island edges too: narrow skin-derived seam triangles can
    # contain no pixel centres, but must never sample the atlas background.
    for f in ob.data.polygons:
        part=sem.data[f.index].value;color=np.array(np.array(palettes['top'])*.8 if part==3 else palettes['top' if part else 'bottom'],dtype=np.uint8)
        loops=list(f.loop_indices)
        for la,lb in zip(loops,loops[1:]+loops[:1]):
            a=np.array(uv.data[la].uv[:])*[1024,-1024]+[0,1024];b=np.array(uv.data[lb].uv[:])*[1024,-1024]+[0,1024]
            for t in np.linspace(0,1,max(2,int(np.linalg.norm(b-a)*2)+1)):
                x,y=np.floor(a*(1-t)+b*t).astype(int);x=int(np.clip(x,0,511));y=int(np.clip(y,512,1023))
                if not cov[y,x]:arr[y,x,:3]=color;cov[y,x]=True
    for _ in range(6):
        valid=cov.copy()
        for dy,dx in [(1,0),(-1,0),(0,1),(0,-1)]:
            sel=np.roll(valid,(dy,dx),(0,1))&~cov;sel[:512]=False;sel[:,512:]=False;arr[sel]=np.roll(arr,(dy,dx),(0,1))[sel];cov|=sel
    assert np.array_equal(arr[:512],old[:512]) and np.array_equal(arr[512:,512:],old[512:,512:])
    write_png(ROOT/'export'/name/(name+'_Outfits.png'),arr)

def remove_body_coplanar(cloth,body):
    """Remove redundant cloth faces coincident with skin; body stays immutable.
    Full posed visibility checks must pass after this rest-pose cleanup.
    """
    points=[];triangles=[];meta=[]
    for ob,kind in [(body,0),(cloth,1)]:
        ob.data.calc_loop_triangles();offset=len(points);points += [ob.matrix_world@v.co for v in ob.data.vertices]
        for t in ob.data.loop_triangles:
            ids=tuple(offset+i for i in t.vertices);a,b,c=[points[i] for i in ids];triangles.append(ids);meta.append((kind,t.polygon_index,(b-a).cross(c-a).normalized()))
    tree=BVHTree.FromPolygons(points,triangles,all_triangles=True);removed=set()
    for i,tri in enumerate(triangles):
        kind,poly,normal=meta[i];a,b,c=[points[j] for j in tri];center=(a+b+c)/3
        for point in [center,*(center.lerp(v,.6) for v in (a,b,c))]:
            for _,_,j,_ in tree.find_nearest_range(point,.001):
                if meta[j][0]==kind or normal.dot(meta[j][2])<.999:continue
                aa,bb,cc=[points[k] for k in triangles[j]];n=meta[j][2];q=point-n*n.dot(point-aa)
                if any((v-u).cross(q-u).dot(n)<-1e-9 for u,v in [(aa,bb),(bb,cc),(cc,aa)]):continue
                removed.add(poly if kind else meta[j][1])
    bm=bmesh.new();bm.from_mesh(cloth.data);bm.faces.ensure_lookup_table();bmesh.ops.delete(bm,geom=[bm.faces[i] for i in removed],context='FACES');bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS');bm.to_mesh(cloth.data);bm.free();return len(removed)

def build(name):
    destination=ROOT/'export'/name;destination.mkdir(parents=True,exist_ok=True)
    for suffix in ['_Atlas.png','_OutfitsMask.png','_ClothMask.png']:
        if not (destination/(name+suffix)).exists():shutil.copyfile(BASE/(name+suffix),destination/(name+suffix))
    bpy.ops.wm.open_mainfile(filepath=str(BASE/(name+'.blend')))
    rig=bpy.data.objects[name];body=bpy.data.objects[name+'_Body'];oldstreet=bpy.data.objects[name+'_Outfit_Street'];sports=[bpy.data.objects[name+'_Outfit_Sport'+str(i)] for i in [1,2,3]];keep=[rig,body,*sports];reset(rig);h=body.dimensions.z;neck=rig.data.bones['neck_01'].head_local.z
    hashes={o.name:fingerprint(o) for o in [body,*sports]};hier=skeleton(rig);mat=oldstreet.data.materials[0]
    target,tc,tf=load_body(ROOT/'work/char005_inputs'/(name+'.blend'),'TargetSkin')
    weights=[{target.vertex_groups[g.group].name:g.weight for g in v.groups if target.vertex_groups[g.group].name in rig.data.bones} for v in target.data.vertices];weight_source=(BVHTree.FromPolygons(tc,tf,all_triangles=True),tc,tf,weights)
    # Accepted straight Member_C trouser topology, fitted through corresponding CC0 body vertices.
    if name in ['Member_A_v2','Member_B','Member_D']:
        pants,src,sc,sf=template(ROOT/'work/char005_inputs/Member_C.blend','Member_C','TrouserTemplate','bottom');warp(pants,src,sc,sf,target,tc,'pants')
    else:
        # Preserve the already accepted C/E Street trouser shape.
        s=sports[0];uv=s.data.uv_layers.active;ids={f.index for f in s.data.polygons if sum(uv.data[i].uv.y for i in f.loop_indices)/len(f.vertices)<.17};pants=subset(s,'StreetPants',ids)
    # Keep the original close-fitting torso, extending its sleeves with the long-sleeve CC0 jacket.
    s=sports[0];uv=s.data.uv_layers.active;ids={f.index for f in s.data.polygons if sum(uv.data[i].uv.y for i in f.loop_indices)/len(f.vertices)>.18};torso=subset(s,'StreetTorso',ids)
    jacket=FIT.get(name,{}).get('top_type','jacket')=='jacket'
    hem=min(v.co.z for v in torso.data.vertices)-.015
    from build_character import shells
    if jacket:
        ids={f.index for f in torso.data.polygons if (f.center.y<0 and abs(f.center.x)<.12) or (f.center.z>h*.78 and abs(f.center.x)<.15)}
        insert=subset(torso,'StreetNeckInsert',ids);bpy.data.objects.remove(torso,do_unlink=True);torso=insert
        insert_budget=FIT.get(name,{}).get('insert_budget',100)
        if len(torso.data.polygons)>insert_budget:
            activate(torso);mod=torso.modifiers.new('Hidden insert budget','DECIMATE');mod.ratio=insert_budget/len(torso.data.polygons);mod.use_collapse_triangulate=True;bpy.ops.object.modifier_apply(modifier=mod.name)
        bm=bmesh.new();bm.from_mesh(torso.data);small=[v for component in shells(bm) if len(component)<12 for v in component]
        if small:bmesh.ops.delete(bm,geom=small,context='VERTS')
        bm.to_mesh(torso.data);bm.free()
        outer,src,sc,sf=template(BASE/'Coach_A_source.blend','Coach_A','LongSleeveTemplate','top');warp(outer,src,sc,sf,target,tc,'top')
        bm=bmesh.new();bm.from_mesh(outer.data)
        for side in ['l','r']:
            bone=rig.data.bones['lowerarm_'+side];direction=(bone.tail_local-bone.head_local).normalized();cut=rig.data.bones['hand_'+side].head_local-direction*.02
            bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),dist=1e-6,plane_co=cut,plane_no=direction,clear_outer=True)
        bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),dist=1e-6,plane_co=(0,0,hem),plane_no=(0,0,1),clear_inner=True);bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS');bm.to_mesh(outer.data);bm.free()
    else:
        # Preserve the reviewed short-sleeve seam positions/weights, simplify only
        # the hidden torso interior, and extend with matching-weight arm fabric.
        bm=bmesh.new();bm.from_mesh(torso.data);protected={v for e in bm.edges if e.is_boundary for v in e.verts}
        for angle in [.12,.2,.3,.4]:
            bm.normal_update();bmesh.ops.dissolve_limit(bm,angle_limit=angle,use_dissolve_boundaries=False,verts=[v for v in bm.verts if v not in protected],edges=[e for e in bm.edges if not any(v in protected for v in e.verts)],delimit=set())
            if sum(len(f.verts)-2 for f in bm.faces)<=500:break
        bmesh.ops.triangulate(bm,faces=list(bm.faces));bm.to_mesh(torso.data);bm.free()
        from char005_street_coverage import expected
        arm_ids=set()
        for f in body.data.polygons:
            center=f.center
            if abs(center.x)>.14 and center.z>h*.55 and expected(center,rig,h,cuff_margin=.015):arm_ids.add(f.index)
        outer=subset(body,'CloseFitLongSleeves',arm_ids)
        bm=bmesh.new();bm.from_mesh(outer.data);boundary={v for e in bm.edges if e.is_boundary for v in e.verts}
        for v in bm.verts:
            side='l' if v.co.x>0 else 'r';a=rig.data.bones['upperarm_'+side].head_local;b=rig.data.bones['lowerarm_'+side].head_local;c=rig.data.bones['hand_'+side].head_local;axes=[]
            for first,last in [(a,b),(b,c)]:
                direction=last-first;t=max(0,min(1,(v.co-first).dot(direction)/direction.length_squared));axes.append(first+direction*t)
            axis=min(axes,key=lambda p:(v.co-p).length_squared);v.co+=(v.co-axis).normalized()*.018
            if v in boundary and v.co.z>b.z+.04:v.co+=(a-b).normalized()*.012
        # Close only the sleeve's hidden end sections. The hand emerges beyond
        # the wrist cap; the upper cap overlaps the original jumper shoulder.
        bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=1e-6);bmesh.ops.holes_fill(bm,edges=[e for e in bm.edges if e.is_boundary],sides=0);bmesh.ops.triangulate(bm,faces=list(bm.faces));duplicates={}
        for face in bm.faces:duplicates.setdefault(frozenset(face.verts),[]).append(face)
        bmesh.ops.delete(bm,geom=[face for group in duplicates.values() if len(group)>1 for face in group],context='FACES')
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(outer.data);bm.free()
        for f in outer.data.polygons:f.use_smooth=True
        print('Jumper torso/sleeve triangles',len(torso.data.polygons),len(outer.data.polygons),flush=True)
        for ob in [torso,outer]:
            activate(ob);bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=math.radians(66),island_margin=.025,area_weight=0,correct_aspect=False,scale_to_bounds=False);bpy.ops.object.mode_set(mode='OBJECT')
    skinuv=body.data.uv_layers.active;skinfaces=[tuple(f.vertices) for f in body.data.polygons if sum(skinuv.data[i].uv.x for i in f.loop_indices)/len(f.vertices)<.5 and sum(skinuv.data[i].uv.y for i in f.loop_indices)/len(f.vertices)>.5]
    skincoords=[v.co.copy() for v in body.data.vertices];skintree=BVHTree.FromPolygons(skincoords,skinfaces,all_triangles=True);skinweights=[{body.vertex_groups[g.group].name:g.weight for g in v.groups} for v in body.data.vertices];actual_source=(skintree,skincoords,skinfaces,skinweights)
    patches=[]
    from char005_street_coverage import expected
    rawfit=FIT.get(name,{})
    fit={'seam_vertices':[i for i in rawfit.get('seam_vertices',[]) if expected(body.data.vertices[i].co,rig,h)],'seam_faces':[face for face in rawfit.get('seam_faces',[]) if any(expected(body.data.vertices[i].co,rig,h) for i in face)]}
    # Fill small gaps between measured panels. A triangle sharing two panel
    # edges costs no extra triangles once its boundary walls are removed;
    # filling three shared edges saves four triangles and smooths the seam.
    pool={tuple(sorted(f.vertices)):tuple(f.vertices) for f in body.data.polygons if len(f.vertices)==3}
    selected={tuple(sorted(face)) for face in fit['seam_faces']};assert selected<=pool.keys()
    while True:
        panel_edges={tuple(sorted((a,b))) for key in selected for a,b in zip(pool[key],pool[key][1:]+pool[key][:1])};added=set()
        for key,face in pool.items():
            if key in selected:continue
            if sum(tuple(sorted((a,b))) in panel_edges for a,b in zip(face,face[1:]+face[:1]))<2:continue
            if expected(sum((body.data.vertices[i].co for i in face),Vector())/3,rig,h):added.add(key)
        if not added:break
        selected|=added
    fit['seam_faces']=[list(pool[key]) for key in sorted(selected)]
    forced_faces=rawfit.get('force_seam_faces',[]);multi_axis=rawfit.get('multi_axis_faces',[])
    face_items=[face for face in fit.get('seam_faces',[]) if rawfit.get('retain_facing_faces') or face not in forced_faces];face_vertices={i for face in fit.get('seam_faces',[]) for i in face};edges={}
    for face in face_items:
        for a,b in zip(face,face[1:]+face[:1]):key=tuple(sorted((a,b)));edges[key]=edges.get(key,0)+1
    facing_vertices=[i for i in fit.get('seam_vertices',[]) if i not in face_vertices or i in rawfit.get('force_seam_vertices',[])]
    extra=8*len(facing_vertices)+2*len(face_items)+2*sum(v==1 for v in edges.values())+sum(24 if face in multi_axis else 8 for face in forced_faces)+48
    budget=10000-extra-len(body.data.polygons)-len(pants.data.polygons)-len(torso.data.polygons)-sum(len(o.data.polygons) for o,_,_ in patches)
    budget=min(budget,FIT.get(name,{}).get('outer_budget',400)) if jacket else budget
    if not jacket:assert len(outer.data.polygons)<=budget,('Long-sleeve fallback budget',budget,len(outer.data.polygons))
    if len(outer.data.polygons)>budget:
        activate(outer);mod=outer.modifiers.new('Street mobile budget','DECIMATE');mod.ratio=budget/len(outer.data.polygons);mod.use_collapse_triangulate=True;bpy.ops.object.modifier_apply(modifier=mod.name)
    # Separate charts within the Street quadrant; the accepted sports quadrants are never repainted.
    for ob,part,rect in [(pants,0,(.004,.004,.31,.16)),(torso,3 if jacket else 1,(.004,.18,.24,.31)),(outer,2 if jacket else 1,(.258,.18,.232,.31)),*patches]:
        for mod in list(ob.modifiers):ob.modifiers.remove(mod)
        ob.parent=rig;ob.matrix_world=body.matrix_world.copy()
        if (ob==outer and jacket) or (ob==pants and name in ['Member_A_v2','Member_B','Member_D']):
            transfer_weights(ob,weight_source)
            ids=[]
            for v in ob.data.vertices:
                q,n,i,d=skintree.find_nearest(v.co)
                if d<.06:
                    ids.append(v.index)
                    ease=.014 if ob==outer else (.025 if v.co.z>h*.32 else .016)
                    # Match the real retained skin near original cuff/weight transitions.
                    if (v.co-q).dot(n)<ease:v.co+=n*(ease-(v.co-q).dot(n))
            transfer_weights(ob,actual_source,indices=ids)
        olduv=ob.data.uv_layers.active;coords=np.array([l.uv[:] for l in olduv.data]);lo=coords.min(0);span=np.maximum(coords.max(0)-lo,1e-6)
        for i,p in enumerate(coords):olduv.data[i].uv=(rect[0]+(p[0]-lo[0])/span[0]*rect[2],rect[1]+(p[1]-lo[1])/span[1]*rect[3])
        olduv.name='Atlas';sem=ob.data.attributes.new('street_part','INT','FACE')
        for f in ob.data.polygons:sem.data[f.index].value=part;f.material_index=0
        ob.data.materials.clear();ob.data.materials.append(mat)
    print('Part budgets',len(pants.data.polygons),len(torso.data.polygons),len(outer.data.polygons),[len(o.data.polygons) for o,_,_ in patches],flush=True)
    street=join(torso,pants);street=join(street,outer)
    for patch,_,_ in patches:street=join(street,patch)
    bm=bmesh.new();bm.from_mesh(street.data);bmesh.ops.triangulate(bm,faces=list(bm.faces));bm.to_mesh(street.data);bm.free()
    remove_coplanar_internals(street)
    calibrations={'Member_A_v2':[(.007970118,-.002129989,.72005099),(-.004875085,-.00168168,.72006315)],'Member_D':[(-.020422669,-.019546587,.671015441)]}
    for pos in calibrations.get(name,[]):
        sv=min(body.data.vertices,key=lambda v:(v.co-Vector(pos)).length_squared);rr=.006
        coords=[sv.co+Vector(axis)*rr for axis in [(1,0,0),(-1,0,0),(0,1,0),(0,-1,0),(0,0,1),(0,0,-1)]];faces=[(4,0,2),(4,2,1),(4,1,3),(4,3,0),(5,2,0),(5,1,2),(5,3,1),(5,0,3)]
        me=bpy.data.meshes.new('StreetSeamThickness');me.from_pydata(coords,[],faces);me.update();piece=bpy.data.objects.new(me.name,me);bpy.context.collection.objects.link(piece);piece.parent=rig;piece.matrix_world=body.matrix_world.copy()
        for g in sv.groups:piece.vertex_groups.new(name=body.vertex_groups[g.group].name).add(list(range(6)),g.weight,'REPLACE')
        uv=me.uv_layers.new(name='Atlas');sem=me.attributes.new('street_part','INT','FACE')
        for f in me.polygons:
            f.use_smooth=True
            for li,xy in zip(f.loop_indices,[(.40,.08),(.404,.08),(.40,.084)]):uv.data[li].uv=xy
        me.materials.append(mat);street=join(street,piece)
    # Thin seam facings around inherited sharp skin folds; exact per-corner bone weights.
    # Shared vertices and boundary walls make adjacent facings one coherent shell.
    forced_faces=rawfit.get('force_seam_faces',[]);face_items=[f for f in fit.get('seam_faces',[]) if rawfit.get('retain_facing_faces') or f not in forced_faces]
    groups=[];remaining=set(range(len(face_items)))
    while remaining:
        todo=[remaining.pop()];component=[]
        while todo:
            index=todo.pop();component.append(face_items[index]);linked=[j for j in remaining if len(set(face_items[index])&set(face_items[j]))>=2]
            for j in linked:remaining.remove(j);todo.append(j)
        groups.append(component)
    for face_items in groups:
        # Duplicate a source vertex for each incident face fan. A boundary can
        # pinch at a vertex even when the complete patch is edge-connected.
        ids=[];corners={}
        for source_id in sorted({i for face in face_items for i in face}):
            remaining={j for j,face in enumerate(face_items) if source_id in face}
            while remaining:
                todo=[remaining.pop()];sector=[]
                while todo:
                    j=todo.pop();sector.append(j);linked=[k for k in remaining if len(set(face_items[j])&set(face_items[k]))>=2]
                    for k in linked:remaining.remove(k);todo.append(k)
                index=len(ids);ids.append(source_id)
                for j in sector:corners[j,source_id]=index
        indexed_faces=[tuple(corners[j,i] for i in face) for j,face in enumerate(face_items)];normals=[Vector() for i in ids];edge_counts={}
        for source_face,face in zip(face_items,indexed_faces):
            vv=[body.data.vertices[i].co for i in source_face];n=(vv[1]-vv[0]).cross(vv[2]-vv[0]).normalized()
            for i in face:normals[i]+=n
            for a,b in zip(face,face[1:]+face[:1]):key=tuple(sorted((a,b)));edge_counts[key]=edge_counts.get(key,0)+1
        for j,i in enumerate(ids):
            if normals[j].length<.01:normals[j]=body.data.vertices[i].normal.copy()
            normals[j].normalize()
        boundary_push=[Vector() for i in ids]
        for face in indexed_faces:
            for a,b in zip(face,face[1:]+face[:1]):
                if edge_counts[tuple(sorted((a,b)))]==1:
                    edge=body.data.vertices[ids[b]].co-body.data.vertices[ids[a]].co;push=edge.cross(normals[a]+normals[b]).normalized();boundary_push[a]+=push;boundary_push[b]+=push
        count=len(ids);coords=[body.data.vertices[i].co+normals[j]*sign*.006 for sign in [-1,1] for j,i in enumerate(ids)];faces=[]
        for tri in indexed_faces:
            a,b,c=tri;faces.extend([(a+count,b+count,c+count),(c,b,a)])
            for a,b in zip(tri,tri[1:]+tri[:1]):
                if edge_counts[tuple(sorted((a,b)))]==1:faces.extend([(a,b,b+count),(a,b+count,a+count)])
        me=bpy.data.meshes.new('ContinuousStreetFacing');me.from_pydata(coords,[],faces);me.update();bm=bmesh.new();bm.from_mesh(me);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(me);bm.free();piece=bpy.data.objects.new(me.name,me);bpy.context.collection.objects.link(piece);piece.parent=rig;piece.matrix_world=body.matrix_world.copy()
        groups={n:piece.vertex_groups.new(name=n) for n in rig.data.bones.keys()}
        for j,i in enumerate(ids+ids):
            for g in body.data.vertices[i].groups:groups[body.vertex_groups[g.group].name].add([j],g.weight,'REPLACE')
        uv=me.uv_layers.new(name='Atlas');sem=me.attributes.new('street_part','INT','FACE')
        for f in me.polygons:
            f.use_smooth=True;part=2 if f.center.z>h*.55 else 0;sem.data[f.index].value=part;yy=.28 if part else .08
            for li,xy in zip(f.loop_indices,[(.40,yy),(.405,yy),(.40,yy+.005)]):uv.data[li].uv=xy
        me.materials.append(mat);street=join(street,piece)
    sphere_counts={}
    for kind,items in [('vertex',facing_vertices),('face',forced_faces)]:
        for item in items:
            if kind=='vertex':
                sv=body.data.vertices[item];key=tuple(round(x,6) for x in sv.co);radius=.006+.003*sphere_counts.get(key,0);sphere_counts[key]=sphere_counts.get(key,0)+1
                rotation=Matrix.Rotation((item*.61803398875)%3.14,3,Vector((.37,.61,.79)).normalized());coords=[sv.co+rotation@Vector(axis)*radius for axis in [(1,0,0),(-1,0,0),(0,1,0),(0,-1,0),(0,0,1),(0,0,-1)]];source=[sv]*6;faces=[(4,0,2),(4,2,1),(4,1,3),(4,3,0),(5,2,0),(5,1,2),(5,3,1),(5,0,3)]
            else:
                vv=[body.data.vertices[i] for i in item];normal=(vv[1].co-vv[0].co).cross(vv[2].co-vv[0].co).normalized();tangent=(vv[1].co-vv[0].co).normalized();bitangent=normal.cross(tangent).normalized();edges=[(vv[(j+1)%3].co-vv[j].co).normalized() for j in range(3)]
                choices=[tangent*math.cos(a)+bitangent*math.sin(a) for a in np.arange(.137,math.tau+.137,math.pi/6)];best=(-1,None)
                for t1 in choices:
                    for t2 in choices:
                        ds=[normal,normal*.6+t1*.8,normal*.8+t2*.6];score=min(1-abs(e.cross(ds[a]).normalized().dot(e.cross(ds[b]).normalized())) for e in edges for a,b in [(0,1),(0,2),(1,2)])
                        if score>best[0]:best=(score,ds)
                directions=best[1] if item in multi_axis else [best[1][1] if rawfit.get('single_axis_style')=='oblique' else normal];coords=[v.co+direction*sign*.018 for direction in directions for sign in [-1,1] for v in vv];source=vv*(2*len(directions));faces=[]
                for offset in range(0,len(source),6):faces += [tuple(offset+i for i in face) for face in [(3,4,5),(2,1,0),(0,1,4),(0,4,3),(1,2,5),(1,5,4),(2,0,3),(2,3,5)]]
            me=bpy.data.meshes.new('StreetSeamFacing');me.from_pydata(coords,[],faces);me.update();piece=bpy.data.objects.new(me.name,me);bpy.context.collection.objects.link(piece);piece.parent=rig;piece.matrix_world=body.matrix_world.copy()
            groups={n:piece.vertex_groups.new(name=n) for n in rig.data.bones.keys()}
            for i,v in enumerate(source):
                for g in v.groups:groups[body.vertex_groups[g.group].name].add([i],g.weight,'REPLACE')
            uv=me.uv_layers.new(name='Atlas');sem=me.attributes.new('street_part','INT','FACE');part=2 if coords[0].z>h*.55 else 0;yy=.28 if part else .08
            for f in me.polygons:
                f.use_smooth=True;sem.data[f.index].value=part
                for li,xy in zip(f.loop_indices,[(.40,yy),(.405,yy),(.40,yy+.005)]):uv.data[li].uv=xy
            me.materials.append(mat);street=join(street,piece)
    if rawfit.get('cleanup_facing_overlaps'):print('Removed redundant facing overlaps',remove_coplanar_internals(street),flush=True)
    if rawfit.get('cleanup_body_overlaps'):print('Removed redundant body/cloth overlaps',remove_body_coplanar(street,body),flush=True)
    bpy.data.objects.remove(oldstreet,do_unlink=True);street.name=street.data.name=name+'_Outfit_Street'
    activate(street);bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL',limit=4);bpy.ops.object.vertex_group_normalize_all(lock_active=False)
    bm=bmesh.new();bm.from_mesh(street.data);bmesh.ops.dissolve_degenerate(bm,edges=list(bm.edges),dist=1e-7);
    from build_character import shells
    part_layer=bm.faces.layers.int.get('street_part')
    tiny_insert=[v for component in shells(bm) if len(component)<12 and all(f[part_layer]==3 for v in component for f in v.link_faces) for v in component]
    if tiny_insert:bmesh.ops.delete(bm,geom=tiny_insert,context='VERTS')
    bmesh.ops.delete(bm,geom=[f for f in bm.faces if f.calc_area()<1e-10],context='FACES');bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS');bmesh.ops.triangulate(bm,faces=list(bm.faces));bm.to_mesh(street.data);bm.free()
    arm=street.modifiers.new('Armature','ARMATURE');arm.object=rig
    write_atlas(name,street,street.data.attributes['street_part'],h,neck,jacket)
    for node in mat.node_tree.nodes:
        if node.type=='TEX_IMAGE':node.image.reload()
    for ob in list(bpy.data.objects):
        if ob not in [*keep,street]:bpy.data.objects.remove(ob,do_unlink=True)
    assert all(fingerprint(bpy.data.objects[n])==v for n,v in hashes.items())
    assert skeleton(rig)==hier
    ntri=len(street.data.polygons);assert ntri<=4000 and ntri+len(body.data.polygons)<=10000,(name,ntri,len(body.data.polygons))
    reset(rig);street.hide_set(True);street.hide_render=True
    bpy.data.orphans_purge(do_recursive=True);bpy.context.preferences.filepaths.save_version=0;bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/(name+'.blend')),compress=True)
    for o in [street,*sports]:o.hide_set(False);o.hide_render=False
    module=importlib.util.spec_from_file_location('street_export',HELPERS/'blender-export-pipelines/scripts/export_asset.py');exporter=importlib.util.module_from_spec(module);module.loader.exec_module(exporter);ex=exporter.run(preset='unity_skeletal',objects=[name],out=str(ROOT/'export'/name/(name+'.fbx')),no_anim=True);assert ex['ok']
    report={'name':name,'street_triangles':ntri,'body_triangles':len(body.data.polygons),'body_plus_street':ntri+len(body.data.polygons),'body_and_sport_fingerprints':hashes,'unchanged':True,'jacket':jacket,'bones':hier,'materials':[m.name for m in body.data.materials]+[mat.name],'street_fingerprint':fingerprint(street)}
    previous=json.loads((REV/(name+'_build.json')).read_text());previous['outfits'][street.name]=ntri;previous['export']=ex;previous['rework']=True;(REV/(name+'_build.json')).write_text(json.dumps(previous,indent=2))
    (REV/(name+'_rework_build.json')).write_text(json.dumps(report,indent=2));return report

def repaint(name):
    bpy.ops.wm.open_mainfile(filepath=str(ROOT/(name+'.blend')));ob=bpy.data.objects[name+'_Outfit_Street'];body=bpy.data.objects[name+'_Body'];rig=bpy.data.objects[name]
    write_atlas(name,ob,ob.data.attributes['street_part'],body.dimensions.z,rig.data.bones['neck_01'].head_local.z,FIT.get(name,{}).get('top_type','jacket')=='jacket')
    return {'name':name,'street_texture_edges_padded':True}

def verify_contract(name):
    pairs=[]
    for file in [BASE/(name+'.fbx'),ROOT/'export'/name/(name+'.fbx')]:
        bpy.ops.wm.read_homefile(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(file))
        rig=next(o for o in bpy.data.objects if o.type=='ARMATURE');meshes=[o for o in bpy.data.objects if o.type=='MESH']
        pairs.append({'layout':sorted(o.name for o in meshes),'mesh_parents':{o.name:(o.parent.name if o.parent else None,o.parent_type,o.parent_bone) for o in meshes},'mesh_rest_transforms':{o.name:[list(row) for row in o.matrix_world] for o in meshes},'materials':sorted({m.name for o in meshes for m in o.data.materials}),'hierarchy':skeleton(rig),'rest':{b.name:[list(row) for row in b.matrix_local] for b in rig.data.bones},'meshes':{o.name:fingerprint(o) for o in meshes if not o.name.endswith('_Street')}})
    before,after=pairs;assert before==after,[(key,before[key]==after[key]) for key in before]
    path=ROOT/'export'/name
    for suffix in ['_Atlas.png','_OutfitsMask.png']:
        assert (BASE/(name+suffix)).read_bytes()==(path/(name+suffix)).read_bytes(),suffix
    old=read_png(BASE/(name+'_Outfits.png'));new=read_png(path/(name+'_Outfits.png'))
    assert np.array_equal(old[:512],new[:512]) and np.array_equal(old[512:,512:],new[512:,512:])
    mask=read_png(path/(name+'_OutfitsMask.png'));assert not mask[512:,:512].any()
    result={'name':name,'drop_in_layout':True,'sport_body_fbx_fingerprints_unchanged':True,'bone_rest_hierarchy_unchanged':True,'material_names_unchanged':True,'body_atlas_mask_bytes_unchanged':True,'sports_atlas_pixels_unchanged':True,'street_mask_black':True,'comparisons':after}
    (REV/(name+'_rework_contract.json')).write_text(json.dumps(result,indent=2));return result

if __name__=='__main__':
    import argparse,traceback
    p=argparse.ArgumentParser();p.add_argument('--name',required=True);p.add_argument('--stage',default='build');a=p.parse_args(sys.argv[sys.argv.index('--')+1:])
    try:print(json.dumps(build(a.name) if a.stage=='build' else (repaint(a.name) if a.stage=='repaint' else verify_contract(a.name))));sys.stdout.flush();sys.stderr.flush();os._exit(0)
    except Exception:traceback.print_exc();sys.stdout.flush();sys.stderr.flush();os._exit(1)
