"""CHAR-004 fitted-garment coverage, hidden-skin deletion and scalp root albedo.
All distances in metres. No reliance on one shared anatomical deletion mask.
"""
from pathlib import Path
import bpy,bmesh,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
ROOT=Path(__file__).resolve().parents[1]

class GarmentSurface:
    def __init__(self,coords,faces):
        self.coords=coords;self.faces=faces;self.tree=BVHTree.FromPolygons(coords,faces,all_triangles=True)
        edges={}
        for face in faces:
            for i,a in enumerate(face):
                b=face[(i+1)%3];key=tuple(sorted((a,b)));edges[key]=edges.get(key,0)+1
        self.boundary_ids={i for e,n in edges.items() if n==1 for i in e}
        self.boundary=[(coords[a],coords[b]) for (a,b),n in edges.items() if n==1]
        self.starts=np.array([a[:] for a,b in self.boundary],float).reshape(-1,3)
        self.deltas=np.array([(b-a)[:] for a,b in self.boundary],float).reshape(-1,3)
        self.lengths=(self.deltas*self.deltas).sum(1).clip(1e-12)
    @classmethod
    def mesh(cls,mesh,filter_fn=None):
        mesh.calc_loop_triangles();return cls([v.co.copy() for v in mesh.vertices],[tuple(t.vertices) for t in mesh.loop_triangles if filter_fn is None or filter_fn(t)])
    def edge_distance(self,p):
        if not len(self.starts):return 10.
        p=np.array(p[:]);t=np.clip(((p-self.starts)*self.deltas).sum(1)/self.lengths,0,1)
        return float(np.sqrt(((self.starts+t[:,None]*self.deltas-p)**2).sum(1).min()))
    def covered(self,p,margin=.012,maxdist=.09):
        q,n,i,d=self.tree.find_nearest(p)
        return d<maxdist and self.edge_distance(q)>margin

def mark_source_scalp(obj):
    group=obj.vertex_groups.get('scalp');attr=obj.data.attributes.new('scalp_roots','FLOAT','POINT')
    if group:
        for v in obj.data.vertices:attr.data[v.index].value=max((g.weight for g in v.groups if g.group==group.index),default=0)

def hide_body(body,suit,settings):
    surface=GarmentSurface.mesh(suit.data)
    bm=bmesh.new();bm.from_mesh(body.data);bm.verts.ensure_lookup_table();bm.faces.ensure_lookup_table()
    # Preserve exposed neck, hands/arms, shins and the under-edge safety band.
    # Coverage comes from each fitted garment's actual surface and open boundaries.
    # KI-213: hands hang beside the hips, close to the fabric but never under it: they stay whole.
    hands={g.index for g in body.vertex_groups if g.name.split('_')[0] in ('hand','thumb','index','middle','ring','pinky')}
    hand={v.index for v in body.data.vertices if sum(g.weight for g in v.groups if g.group in hands)>.5}
    neck=settings['_neck_z'];covered={v: v.co.z<neck+.025 and v.index not in hand and surface.covered(v.co) for v in bm.verts}
    remove=[]
    for f in bm.faces:
        c=f.calc_center_median()
        if all(covered[v] for v in f.verts) and surface.covered(c):remove.append(f)
    before=len(bm.faces);bmesh.ops.delete(bm,geom=remove,context='FACES')
    bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS')
    bm.to_mesh(body.data);bm.free();body.data.update()
    # Remaining covered vertices belong to transition faces across an opening.
    # Seat them below the garment and give them the garment's interpolated weights.
    hand={v.index for v in body.data.vertices if sum(g.weight for g in v.groups if g.group in hands)>.5} # indices moved
    ids=[v.index for v in body.data.vertices if v.co.z<neck+.025 and v.index not in hand and surface.covered(v.co)]
    # Copy one garment vertex's exact weights rather than barycentric averages.
    # LBS of averaged weights/positions differs from averaging deformed triangle corners,
    # which previously let transition skin drift through shoulders during walk/talk.
    groups={g.name:g for g in body.vertex_groups}
    for group in body.vertex_groups:group.remove(ids)
    for i in ids:
        v=body.data.vertices[i];point,normal,ti,d=surface.tree.find_nearest(v.co)
        nearest=min(surface.faces[ti],key=lambda j:(suit.data.vertices[j].co-v.co).length_squared)
        clothv=suit.data.vertices[nearest];original=v.co.copy();v.co=clothv.co-clothv.normal*.008+(original-clothv.co)*.03
        for item in clothv.groups:
            name=suit.vertex_groups[item.group].name
            if name not in groups:groups[name]=body.vertex_groups.new(name=name)
            groups[name].add([i],item.weight,'REPLACE')
    body.data.update()
    bm=bmesh.new();bm.from_mesh(body.data)
    # Extend each exposed skin shell just under one true garment-opening edge.
    # The narrow seam sits inside the opening's safety band and follows that exact cloth vertex.
    from build_character import shells
    seam_added=0;deform=bm.verts.layers.deform.verify()
    for shell in list(shells(bm)):
        boundary={e for v in shell for e in v.link_edges if e.is_boundary}
        candidates=[]
        for e in boundary:
            mid=(e.verts[0].co+e.verts[1].co)/2;q,n,ti,d=surface.tree.find_nearest(mid)
            if d<.05 and surface.edge_distance(q)<.025:candidates.append((d,e,mid))
        if not candidates:continue
        _,edge,mid=min(candidates,key=lambda x:x[0]);j=min(surface.boundary_ids,key=lambda j:(suit.data.vertices[j].co-mid).length_squared)
        cv=suit.data.vertices[j]
        if (cv.co-mid).length>.06:continue
        loop=edge.link_loops[0];a=loop.link_loop_next.vert;b=loop.vert
        co=cv.co-cv.normal*.0001
        if (a.co-b.co).cross(co-a.co).length<1e-7:continue
        apex=bm.verts.new(co)
        for item in cv.groups:
            name=suit.vertex_groups[item.group].name
            if name not in groups:groups[name]=body.vertex_groups.new(name=name)
            apex[deform][groups[name].index]=item.weight
        f=bm.faces.new((a,b,apex));f.material_index=0
        for uv in bm.loops.layers.uv.values():
            values={l.vert:l[uv].uv.copy() for l in loop.face.loops};center=sum(values.values(),Vector((0,0)))/len(values)
            for l in f.loops:l[uv].uv=values.get(l.vert,center)
        seam_added+=1
    bmesh.ops.dissolve_degenerate(bm,edges=list(bm.edges),dist=1e-6)
    bmesh.ops.delete(bm,geom=[f for f in bm.faces if f.calc_area()<1e-10],context='FACES')
    bmesh.ops.delete(bm,geom=[e for e in bm.edges if not e.link_faces],context='EDGES')
    bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS')
    if any(e.is_manifold and not e.is_contiguous for e in bm.edges):bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bmesh.ops.triangulate(bm,faces=list(bm.faces));bm.to_mesh(body.data);bm.free();body.data.update()
    return {'body_faces_before':before,'body_faces_removed':before-len(body.data.polygons)+seam_added,'opening_seam_triangles_added':seam_added,'body_faces_after':len(body.data.polygons),'transition_vertices_bound':len(ids),'coverage_margin_m':.012,'transition_binding':'exact garment vertex and matching weights, 8 mm inset; 0.1 mm inset opening seam'}

def hide_jacket_lining(obj):
    """Retain the visible front insert/collar; strip inner surfaces covered by the outer jacket."""
    me=obj.data;layer=me.attributes.get('garment_layer')
    if layer is None:return 0
    outer=GarmentSurface.mesh(me,lambda t:layer.data[t.polygon_index].value==1)
    remove=[]
    for f in me.polygons:
        if layer.data[f.index].value!=2:continue
        pts=[me.vertices[i].co for i in f.vertices];center=sum(pts,Vector())/len(pts)
        if outer.covered(center,margin=.007,maxdist=.13) and all(outer.covered(p,margin=.004,maxdist=.14) for p in pts):remove.append(f.index)
    bm=bmesh.new();bm.from_mesh(me);bm.faces.ensure_lookup_table();bmesh.ops.delete(bm,geom=[bm.faces[i] for i in remove],context='FACES');bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS');bm.to_mesh(me);bm.free()
    return len(remove)

def paint_scalp(body,settings,write_png):
    mat=body.data.materials[0];tex=next(n for n in mat.node_tree.nodes if n.type=='TEX_IMAGE');im=tex.image
    # Exported skin occupies only 512² atlas pixels. Avoid multi-megapixel float copies.
    if max(im.size)>1024:im.scale(1024,1024)
    w,h=im.size
    pixels=np.empty((h,w,4),'f');im.pixels.foreach_get(pixels.ravel());pixels=pixels[::-1].copy()
    work = settings.get('outfit', {}).get('type') == 'work'
    # MakeHuman's byte textures already carry sRGB values. Preserve those values
    # when painting the workwear scalp so the skin isn't gamma-encoded twice.
    if not work:
        rgb=pixels[:,:,:3];pixels[:,:,:3]=np.where(rgb<=.0031308,rgb*12.92,1.055*np.maximum(rgb,0)**(1/2.4)-.055)
    root=np.array(settings['scalp_root_rgb'],float)/255
    coverage=body.data.attributes.get('scalp_roots');uv=body.data.uv_layers['Original'];body.data.calc_loop_triangles();painted=0
    for tri in body.data.loop_triangles:
        vals=np.array([coverage.data[i].value for i in tri.vertices])
        if vals.max()<.01:continue
        co=np.array([uv.data[i].uv[:] for i in tri.loops]);pts=co*np.array([w-1,-(h-1)])+np.array([0,h-1]);a,b,c=pts
        lo=np.floor(pts.min(0)).astype(int).clip(0,[w-1,h-1]);hi=np.ceil(pts.max(0)).astype(int).clip(0,[w-1,h-1]);x0,y0=lo;x1,y1=hi
        den=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1])
        if abs(den)<1e-10:continue
        y,x=np.mgrid[y0:y1+1,x0:x1+1];u=((b[1]-c[1])*(x+.5-c[0])+(c[0]-b[0])*(y+.5-c[1]))/den;v=((c[1]-a[1])*(x+.5-c[0])+(a[0]-c[0])*(y+.5-c[1]))/den;t=1-u-v
        inside=(u>=-.005)&(v>=-.005)&(t>=-.005);alpha=np.clip((u*vals[0]+v*vals[1]+t*vals[2])/.55,0,1)*inside
        # Very subtle roots/strand texture; no text or external raster source.
        grain=1+.035*np.sin(x*.48+y*.79);color=root[None,None,:]*grain[:,:,None]
        patch=pixels[y0:y1+1,x0:x1+1,:3];patch[:]=patch*(1-alpha[:,:,None])+color*alpha[:,:,None];painted+=int((alpha>.5).sum())
    folder = 'workwear' if work else 'sportswear'
    path=ROOT/'textures'/folder/(settings['name']+'_ScalpSkin.png');write_png(path,np.uint8(np.rint(np.clip(pixels,0,1)*255)));tex.image=bpy.data.images.load(str(path),check_existing=False)
    return {'scalp_source_pixels_painted':painted,'root_rgb':settings['scalp_root_rgb'],'texture':str(path)}

class GarmentVolume:
    """Union of garment components, with openings capped ONLY for the inside/outside test.
    Nearest-face signs are unreliable at concave armpits and layered lapels. Per-component
    parity avoids cancelling overlapping shirt/trouser/lining volumes against each other.
    """
    def __init__(self,coords,faces):
        self.trees=[];bm=bmesh.new();mapping={}
        for face in faces:
            vv=[]
            for i in face:
                if i not in mapping:mapping[i]=bm.verts.new(coords[i])
                vv.append(mapping[i])
            try:bm.faces.new(vv)
            except ValueError:pass
        from build_character import shells
        for verts in shells(bm):
            fs={f for v in verts for f in v.link_faces}
            if len(fs)<4:continue
            sub=bmesh.new();vs={v:sub.verts.new(v.co) for v in verts}
            for f in fs:sub.faces.new([vs[v] for v in f.verts])
            boundary=[e for e in sub.edges if e.is_boundary]
            if boundary:bmesh.ops.holes_fill(sub,edges=boundary,sides=0)
            bmesh.ops.triangulate(sub,faces=list(sub.faces));sub.verts.ensure_lookup_table()
            self.trees.append(BVHTree.FromPolygons([v.co.copy() for v in sub.verts],[tuple(v.index for v in f.verts) for f in sub.faces],all_triangles=True));sub.free()
        bm.free()
    def contains(self,p):
        for tree in self.trees:
            votes=0
            for direction in [(0.193,.371,.908),(-.627,.741,.24),(.71,-.512,.483)]:
                ray=Vector(direction).normalized();origin=p+ray*1e-6;hits=0
                for _ in range(100):
                    q,_,_,d=tree.ray_cast(origin,ray)
                    if q is None:break
                    hits+=1;origin=q+ray*1e-5
                votes+=hits%2
            if votes>=2:return True
        return False

def remove_hidden_skin_overlaps(obj):
    """Delete skin fold triangles lying against the fabric (and duplicate hidden skin folds)."""
    me=obj.data;points=[v.co.copy() for v in me.vertices];faces=[tuple(f.vertices) for f in me.polygons]
    clothslots={i for i,m in enumerate(me.materials) if m and m.name.startswith('Bake_clothes')}
    tree=BVHTree.FromPolygons(points,faces,all_triangles=True);remove=set()
    for i,f in enumerate(me.polygons):
        if f.material_index!=0 or i in remove:continue
        a,b,c=(points[j] for j in faces[i]);center=(a+b+c)/3
        for p in [center,*(center.lerp(v,.6) for v in (a,b,c))]:
            for q,n,j,d in tree.find_nearest_range(p,.0011):
                if j==i or j in remove or set(faces[i])&set(faces[j]) or n.dot(f.normal)<.999:continue
                other=me.polygons[j].material_index
                if other not in clothslots and other!=0:continue
                aa,bb,cc=(points[k] for k in faces[j]);proj=p-n*n.dot(p-aa)
                if any((v-u).cross(proj-u).dot(n)<-1e-9 for u,v in [(aa,bb),(bb,cc),(cc,aa)]):continue
                remove.add(i if other in clothslots else (j if (p-q).dot(n)>0 else i))
    bm=bmesh.new();bm.from_mesh(me);bm.faces.ensure_lookup_table();bmesh.ops.delete(bm,geom=[bm.faces[i] for i in remove],context='FACES');bmesh.ops.delete(bm,geom=[e for e in bm.edges if not e.link_faces],context='EDGES');bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS');bm.to_mesh(me);bm.free();return len(remove)

def remove_enclosed_skin_faces(obj):
    """Remove transition triangles wholly inside the garment union, including under-edge corners."""
    me=obj.data;me.calc_loop_triangles();clothslots={i for i,m in enumerate(me.materials) if m and m.name.startswith('Bake_clothes')}
    faces=[tuple(t.vertices) for t in me.loop_triangles if me.polygons[t.polygon_index].material_index in clothslots]
    coords=[v.co.copy() for v in me.vertices];surface=GarmentSurface(coords,faces);volume=GarmentVolume(coords,faces);flag=me.attributes['cloth_covered_skin'];remove=[];inside={}
    for f in me.polygons:
        if f.material_index!=0 or not any(flag.data[i].value>.5 for i in f.vertices):continue
        center=sum((coords[i] for i in f.vertices),Vector())/len(f.vertices)
        if not surface.covered(center,margin=.006):continue
        for i in f.vertices:
            if i not in inside:inside[i]=surface.tree.find_nearest(coords[i])[3]<.0005 or volume.contains(coords[i])
        if all(inside[i] for i in f.vertices):remove.append(f.index)
    bm=bmesh.new();bm.from_mesh(me);bm.faces.ensure_lookup_table();bmesh.ops.delete(bm,geom=[bm.faces[i] for i in remove],context='FACES');bmesh.ops.delete(bm,geom=[e for e in bm.edges if not e.link_faces],context='EDGES');bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS');bm.to_mesh(me);bm.free();return len(remove)
