"""CHAR-003: garment alterations and original UV-space sports-fabric maps.
Called by build_character.py after fitting CC0 garments; all choices live in each spec.
"""
from pathlib import Path
import bpy,bmesh,numpy as np
from mathutils import Vector
from mathutils.kdtree import KDTree
import make_workwear

ROOT=Path(__file__).resolve().parents[1]

def restore_legs(body,settings):
    if settings.get('outfit',{}).get('bottom')!='shorts':return
    height=max(v.co.z for v in body.data.vertices)
    cutoff=settings['outfit'].get('hem_fraction',.43)*height
    settings['_hem_z']=cutoff
    for mod in body.modifiers:
        if mod.type=='MASK' and mod.name.startswith('Delete.') and settings['clothes'] in mod.name:
            group=body.vertex_groups[mod.vertex_group]
            ids=[v.index for v in body.data.vertices if v.co.z<cutoff-.006]
            group.remove(ids)

def alter(obj,rig,settings):
    opt=settings['outfit'];bm=bmesh.new();bm.from_mesh(obj.data)
    if opt['bottom']=='shorts':
        hem=settings['_hem_z']
        bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),dist=1e-6,plane_co=(0,0,hem),plane_no=(0,0,1),clear_inner=True)
        # Sew a folded annular hem to each leg opening. Interpolated cut weights and UVs survive.
        edges=[e for e in bm.edges if e.is_boundary and all(abs(v.co.z-hem)<1e-5 for v in e.verts)]
        if edges:
            result=bmesh.ops.extrude_edge_only(bm,edges=edges,use_select_history=False)
            vv=[v for v in result['geom'] if isinstance(v,bmesh.types.BMVert)]
            for v in vv:
                side=1 if v.co.x>0 else -1
                v.co.x=side*.105+(v.co.x-side*.105)*.975
                v.co.y*=.975;v.co.z+=.004
            uv=bm.loops.layers.uv.active
            for face in [f for f in result['geom'] if isinstance(f,bmesh.types.BMFace)]:
                face.material_index=0
                for loop,co in zip(face.loops,[(.94,.94),(.97,.94),(.97,.97),(.94,.97)]):loop[uv].uv=co
    # Give the sports fabric a little ease relative to close-fitting denim.
    bm.normal_update()
    for v in bm.verts:
        if all(f.material_index==0 for f in v.link_faces):
            if make_workwear.enabled(settings):
                make_workwear.alter_vertex(v, settings)
            else:
                v.co+=v.normal*(.012 if v.co.z<settings['_height']*.48 else -.004)
        elif all(f.material_index==1 for f in v.link_faces):
            if make_workwear.enabled(settings):
                dist = v.co.z - settings["_work_top_hem"]
                v.co += v.normal * (.019 * max(0, 1-dist/.18))
            elif v.co.z < settings['_height']*.61:
                v.co += v.normal*.007
    for v in bm.verts:
        if all(f.material_index==1 for f in v.link_faces) and abs(v.co.x)<.13 and settings['_neck_z']-.15<v.co.z<settings['_neck_z']+.025:
            v.co+=v.normal*opt.get('neck_ease_m',0)
    bm.to_mesh(obj.data);bm.free()
    if opt.get('top') in ('polo', 'work_shirt'):add_collar(obj,rig)
    obj.data.update()

def add_collar(obj,rig):
    """Fold two existing neckline boundary edges outward into attached collar tabs."""
    bm=bmesh.new();bm.from_mesh(obj.data);bm.normal_update();uv=bm.loops.layers.uv.active
    z=rig.data.bones['neck_01'].head_local.z
    candidates=[e for e in bm.edges if e.is_boundary and all(f.material_index==1 for f in e.link_faces)]
    for sign in (-1,1):
        target=Vector((sign*.045,-.07,z-.025))
        edge=min(candidates,key=lambda e:((e.verts[0].co+e.verts[1].co)/2-target).length)
        for step in range(2):
            result=bmesh.ops.extrude_edge_only(bm,edges=[edge])
            newverts=[v for v in result['geom'] if isinstance(v,bmesh.types.BMVert)]
            for v in newverts:v.co+=Vector((sign*.008,-.014,-.028))
            faces=[f for f in result['geom'] if isinstance(f,bmesh.types.BMFace)]
            for face in faces:
                face.material_index=1
                for loop,co in zip(face.loops,[(.86,.92),(.91,.92),(.91,.97),(.86,.97)]):loop[uv].uv=co
            edge=next(e for e in result['geom'] if isinstance(e,bmesh.types.BMEdge) and all(v in newverts for v in e.verts))
    bm.to_mesh(obj.data);bm.free()


def transfer_weights(obj,source,indices=None):
    """Barycentric skin weights from the full, fitted source body (including hidden skin)."""
    tree,coords,triangles,weights=source
    indices=list(indices) if indices is not None else [v.index for v in obj.data.vertices]
    chosen=set(indices)
    for group in obj.vertex_groups:group.remove(indices)
    names={g.name:g for g in obj.vertex_groups}
    for v in obj.data.vertices:
        if v.index not in chosen:continue
        p,n,i,d=tree.find_nearest(v.co);ids=triangles[i];a,b,c=(coords[j] for j in ids)
        e0=b-a;e1=c-a;ep=p-a;d00=e0.dot(e0);d01=e0.dot(e1);d11=e1.dot(e1);d20=ep.dot(e0);d21=ep.dot(e1);den=d00*d11-d01*d01
        if abs(den)<1e-12:mix=[1.,0.,0.]
        else:
            vb=(d11*d20-d01*d21)/den;vc=(d00*d21-d01*d20)/den;mix=[1-vb-vc,vb,vc]
        out={}
        for j,w in zip(ids,mix):
            for name,weight in weights[j].items():out[name]=out.get(name,0)+max(0,w)*weight
        for name,w in out.items():
            if w>1e-7:
                if name not in names:names[name]=obj.vertex_groups.new(name=name)
                names[name].add([v.index],w,'REPLACE')


def texture(obj,settings,write_png,shoes=False):
    """Rasterize world-position design details into the source garment UVs, no source photos used."""
    n=1024;opt=settings['outfit'];yy,xx=np.mgrid[:n,:n]
    knit=(np.sin(xx*1.31)*np.sin(yy*1.47)+np.sin(xx*.13+yy*.17))*.65
    base=np.full((n,n,4),255.,dtype=np.float32);base[:,:,:3]=190+knit[:,:,None]
    work = make_workwear.enabled(settings)
    filled = np.zeros((n, n), dtype=bool) if work else None
    obj.data.calc_loop_triangles();uv=obj.data.uv_layers.active
    colors=np.array(opt.get('bottom_color',[28,34,46]),float)
    for tri in obj.data.loop_triangles:
        uvco=np.array([uv.data[i].uv[:] for i in tri.loops]);pts=uvco*np.array([n-1,-(n-1)])+np.array([0,n-1])
        xmin,ymin=np.floor(pts.min(0)).astype(int).clip(0,n-1);xmax,ymax=np.ceil(pts.max(0)).astype(int).clip(0,n-1)
        if xmax<xmin or ymax<ymin:continue
        u,v,w=pts;det=(v[1]-w[1])*(u[0]-w[0])+(w[0]-v[0])*(u[1]-w[1])
        if abs(det)<1e-8:continue
        gy,gx=np.mgrid[ymin:ymax+1,xmin:xmax+1];px=gx+.5;py=gy+.5
        a=((v[1]-w[1])*(px-w[0])+(w[0]-v[0])*(py-w[1]))/det
        b=((w[1]-u[1])*(px-w[0])+(u[0]-w[0])*(py-w[1]))/det;c=1-a-b;inside=(a>=-.01)&(b>=-.01)&(c>=-.01)
        co=np.array([obj.data.vertices[i].co[:] for i in tri.vertices]);pos=a[:,:,None]*co[0]+b[:,:,None]*co[1]+c[:,:,None]*co[2]
        x,y,z=pos[:,:,0],pos[:,:,1],pos[:,:,2]
        rgb=np.broadcast_to(np.array([192,198,204.]),(*a.shape,3)).copy()
        if work:
            rgb = make_workwear.paint(settings, pos, tri.material_index == 1, shoes)
            filled[ymin:ymax+1, xmin:xmax+1] |= inside
        elif shoes:
            rgb[:]=[216,220,221];rgb[z<.045]=[60,68,79]
            rgb[(z>.05)&(z<.068)]=[165,172,184]
            rgb[(z<.11)&(y<-.13)&(np.sin(y*280)>0.45)]=[155,163,176]
        elif tri.material_index==0:
            rgb[:]=colors
            # Thin outer-leg stripe follows each leg axis.
            zmin,zmax=co[:,2].min(),co[:,2].max()
            stripe=(abs(x)>.18)&(abs(y-.008)<.012)
            rgb[stripe]=[145,154,168]
            if opt['bottom']=='shorts':rgb[(z<settings['_hem_z']+.018)]=colors*.78
        else:
            # Plain breathable shirt with restrained side/sleeve accents.
            rgb[(abs(x)>.17)&(abs(y)<.048)]=[132,145,158]
            if opt['top']=='jacket':
                zipline=(abs(x)<.007)&(y<-.055);rgb[zipline]=[65,77,91]
                rgb[(abs(x)>.24)&(z>settings['_height']*.66)]=[224,228,231]
            if opt['top']=='polo':
                neck=settings['_neck_z'];front=y<-.04
                placket=(abs(x)<.008)&front&(z>neck-.19)&(z<neck-.07);rgb[placket]=[86,103,120]
                # Two pointed collar leaves, rather than a broad U-shaped bib.
                for side in (-1,1):
                    px=x*side
                    a=(.015,neck-.015);b=(.095,neck+.005);c=(.065,neck-.10)
                    cross=[]
                    for u,v in [(a,b),(b,c),(c,a)]:cross.append((v[0]-u[0])*(z-u[1])-(v[1]-u[1])*(px-u[0]))
                    collar=front&((cross[0]<=0)&(cross[1]<=0)&(cross[2]<=0))
                    rgb[collar]=[137,154,171]
                for bz in [neck-.115,neck-.16]:rgb[front&((x*x+(z-bz)**2)<.0025**2)]=[222,225,228]
        rgb+=knit[ymin:ymax+1,xmin:xmax+1,None]
        patch=base[ymin:ymax+1,xmin:xmax+1,:3];patch[inside]=rgb[inside]
    if work:
        # Extend UV island edge colours into their filtering gutters.
        for _ in range(4):
            previous = filled.copy()
            for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
                neighbors = np.roll(previous, (dy, dx), axis=(0, 1)) & ~filled
                base[neighbors] = np.roll(base, (dy, dx), axis=(0, 1))[neighbors]
                filled |= neighbors
        path = ROOT / 'textures/workwear' / f"{settings['name']}_{'Boots' if shoes else 'Uniform'}.png"
        path.parent.mkdir(parents=True, exist_ok=True)
        write_png(path, np.uint8(np.clip(base, 0, 255)))
        return path
    path=ROOT/'textures/sportswear'/f"{settings['name']}_{'CourtShoes' if shoes else 'Outfit'}.png";path.parent.mkdir(parents=True,exist_ok=True)
    write_png(path,np.uint8(np.clip(base,0,255)))
    return path

def remove_coplanar_internals(obj,material_index=None):
    """Remove occluded, same-facing triangles in overlapping source garment folds."""
    from mathutils.bvhtree import BVHTree
    me=obj.data;points=[v.co.copy() for v in me.vertices];faces=[tuple(f.vertices) for f in me.polygons]
    tree=BVHTree.FromPolygons(points,faces,all_triangles=True);removed=set()
    for i,f in enumerate(me.polygons):
        if i in removed or (material_index is not None and f.material_index!=material_index):continue
        a,b,c=[points[k] for k in faces[i]];center=(a+b+c)/3
        for p in [center,*(center.lerp(v,.6) for v in (a,b,c))]:
            for q,n,j,d in tree.find_nearest_range(p,.0012):
                if j==i or j in removed or set(faces[i])&set(faces[j]) or n.dot(f.normal)<.998:continue
                if material_index is not None and me.polygons[j].material_index!=material_index:continue
                aa,bb,cc=[points[k] for k in faces[j]];proj=p-n*n.dot(p-aa)
                if any((v-u).cross(proj-u).dot(n)<-1e-9 for u,v in [(aa,bb),(bb,cc),(cc,aa)]):continue
                removed.add(j if (p-q).dot(n)>0 else i)
    bm=bmesh.new();bm.from_mesh(me);bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm,geom=[bm.faces[i] for i in removed],context='FACES')
    bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS')
    bm.to_mesh(me);bm.free();return len(removed)

def seat_short_cuffs(body,suit,settings):
    """Bind exposed skin rim to the folded short hem, so the two remain nested when posed."""
    if settings.get('outfit',{}).get('bottom')!='shorts':return
    from mathutils.bvhtree import BVHTree
    me=suit.data;me.calc_loop_triangles();coords=[v.co.copy() for v in me.vertices]
    triangles=[tuple(f.vertices) for f in me.loop_triangles if me.polygons[f.polygon_index].material_index==0]
    tree=BVHTree.FromPolygons(coords,triangles,all_triangles=True)
    weights=[{suit.vertex_groups[g.group].name:g.weight for g in v.groups} for v in me.vertices]
    bm=bmesh.new();bm.from_mesh(body.data);bm.verts.ensure_lookup_table();hem=settings['_hem_z']
    ids=[v.index for v in bm.verts if v.is_boundary and abs(v.co.z-hem)<.065];bm.free()
    for i in ids:
        v=body.data.vertices[i];point,normal,_,d=tree.find_nearest(v.co)
        if d<.07:v.co=point-normal*.005
    transfer_weights(body,(tree,coords,triangles,weights),indices=ids)
    body.data.update()

def seat_upper_cuffs(body,suit,settings):
    if not settings.get('seat_upper_cuffs'):return
    from mathutils.bvhtree import BVHTree
    me=suit.data;me.calc_loop_triangles();coords=[v.co.copy() for v in me.vertices]
    tris=[tuple(f.vertices) for f in me.loop_triangles if me.polygons[f.polygon_index].material_index==1]
    tree=BVHTree.FromPolygons(coords,tris,all_triangles=True)
    weights=[{suit.vertex_groups[g.group].name:g.weight for g in v.groups} for v in me.vertices]
    bm=bmesh.new();bm.from_mesh(body.data);bm.verts.ensure_lookup_table()
    ids=[v.index for v in bm.verts if v.is_boundary and settings['_height']*.6<v.co.z<settings['_neck_z']+.02 and tree.find_nearest(v.co)[3]<.035];bm.free()
    for i in ids:
        v=body.data.vertices[i];p,n,_,d=tree.find_nearest(v.co);v.co=p-n*.004
    transfer_weights(body,(tree,coords,tris,weights),indices=ids);body.data.update()
