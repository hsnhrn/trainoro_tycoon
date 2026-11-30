import bpy,sys,json,os
from pathlib import Path
from mathutils.bvhtree import BVHTree
sys.path.insert(0,'/home/hsn548/.claude/plugins/cache/blender-agent-skills/blender-agent-skills/1.1.0/skills/blender-asset-qa/scripts')
import qa_check
name=Path(bpy.data.filepath).stem;ob=bpy.data.objects[name+'_Mesh'];me=ob.data;me.calc_loop_triangles();vs=[v.co.copy() for v in me.vertices];tris=[tuple(f.vertices) for f in me.loop_triangles];bvh=BVHTree.FromPolygons(vs,tris,all_triangles=True);uv=me.uv_layers.active;out=[];seen=set()
for i,t in enumerate(tris):
 a,b,c=[vs[k] for k in t];n=(b-a).cross(c-a).normalized();cen=(a+b+c)/3
 for p in [cen,cen.lerp(a,.6),cen.lerp(b,.6),cen.lerp(c,.6)]:
  for _,n2,j,_ in bvh.find_nearest_range(p,.001):
   if j==i or set(t)&set(tris[j]) or n.dot(n2)<.999:continue
   aa,bb,cc=[vs[k] for k in tris[j]];q=p-n2*n2.dot(p-aa)
   if not qa_check._point_in_tri(q,aa,bb,cc,n2):continue
   if (min(i,j),max(i,j)) in seen:continue
   seen.add((min(i,j),max(i,j)))
   us=[]
   for ti in [i,j]:us.append([list(uv.data[k].uv) for k in me.loop_triangles[ti].loops])
   out.append({'triangles':[i,j],'point':list(p),'uv':us})
print('@@JSON@@'+json.dumps({'name':name,'zfight':out}));sys.stdout.flush();os._exit(0)
