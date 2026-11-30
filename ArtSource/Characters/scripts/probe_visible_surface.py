import bpy,sys,json,os
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
ROOT=Path(__file__).resolve().parents[1];sys.path.insert(0,str(Path(__file__).resolve().parent))
from check_cloth_hair import reset,forehand_frames
n='Coach_B';r=bpy.data.objects[n];m=bpy.data.objects[n+'_Mesh'];reset(r);h=m.dimensions.z
from check_cloth_hair import parts
from cloth_hair_fixes import GarmentSurface,GarmentVolume
skin,cloth=parts(m.data);surf=GarmentSurface([v.co.copy() for v in m.data.vertices],cloth);m.data.calc_loop_triangles();tri=m.data.loop_triangles[3495];coords=[m.data.vertices[i].co for i in tri.vertices];center=sum(coords,Vector())/3;cov=m.data.attributes['cloth_covered_skin'];print('REST',json.dumps({'verts':list(tri.vertices),'coords':[list(p) for p in coords],'flags':[cov.data[i].value for i in tri.vertices],'center':list(center),'covered':surf.covered(center,margin=.006),'inside':[GarmentVolume(surf.coords,cloth).contains(p) for p in coords],'edge_distance':surf.edge_distance(surf.tree.find_nearest(center)[0])}),flush=True)
a,frames=forehand_frames(r);bpy.context.scene.frame_set(frames['forehand_backswing']);bpy.context.view_layer.update()
target=Vector((0,r.location.y,h*.5));pos=Vector((0,4+r.location.y,target.z+3.36));rot=(target-pos).to_track_quat('-Z','Y');normal=rot@Vector((0,0,-1));ev=m.evaluated_get(bpy.context.evaluated_depsgraph_get());me=ev.to_mesh();me.calc_loop_triangles();tree=BVHTree.FromPolygons([m.matrix_world@v.co for v in me.vertices],[tuple(t.vertices) for t in me.loop_triangles],all_triangles=True);uv=me.uv_layers['Atlas'];out=[]
for y in range(187,194):
 for x in range(244,251):
  offset=Vector(((x+.5-224)/560*h*1.17,(280-y-.5)/560*h*1.17,0));origin=pos+rot@offset;p,nn,i,d=tree.ray_cast(origin,normal)
  if i is None:continue
  tri=me.loop_triangles[i];u=sum((uv.data[j].uv for j in tri.loops),Vector((0,0)))/3
  out.append({'pixel':[x,y],'triangle':i,'uv':list(u),'part':'skin' if u.x<.5 and u.y>.5 else 'garment'})
print('@@JSON@@'+json.dumps(out));sys.stdout.flush();os._exit(0)
