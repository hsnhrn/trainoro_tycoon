import sys,os,json,bpy
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from char005_review import *
def visible_probes(obj,probes):
 ev=obj.evaluated_get(bpy.context.evaluated_depsgraph_get());me=ev.to_mesh();me.calc_loop_triangles();world=obj.matrix_world
 tree=BVHTree.FromPolygons([world@v.co for v in me.vertices],[tuple(t.vertices) for t in me.loop_triangles],all_triangles=True);out=[]
 for probe in probes:
  point=world@sum((me.vertices[i].co*w for i,w in zip(probe['vertices'],probe['weights'])),Vector())
  for d in [(0,1,-.15),(0,-1,-.5),(1,0,-.1),(-1,0,-.1)]:
   ray=Vector(d).normalized();q,_,j,_=tree.ray_cast(point-ray*8,ray)
   if j is not None and me.loop_triangles[j].polygon_index==probe['polygon'] and (q-point).length<.001:out.append(probe);break
 ev.to_mesh_clear();return out
try:
 n=sys.argv[-1];bpy.ops.wm.open_mainfile(filepath=str(ROOT/(n+'.blend')));r=bpy.data.objects[n];b=bpy.data.objects[n+'_Body'];c=bpy.data.objects[n+'_Outfit_Street'];reset(r);start=r.location.copy();meta=poses(r);reset(r)
 a=subset(b,'DiagnosticBody',set(range(len(b.data.polygons))));copy=subset(c,'DiagnosticCloth',set(range(len(c.data.polygons))));a.hide_set(False);copy.hide_set(False);o=join(a,copy);o.hide_render=True
 checks=json.loads((REV/(n+'_checks.json')).read_text())['outfits'][n+'_Outfit_Street']['poses'];out={}
 for label,pose in meta:
  v=checks[label]
  if not(v['visible_vertex_samples'] or max(v['visible_face_samples'].values())):continue
  apply(r,pose,start);_,ids,hits=direct_visibility(o,v.get('visibility_candidate_indices',v['outside_vertex_indices']),v.get('visibility_candidate_faces',v['outside_face_samples']))
  out[label]={'outside':[(i,list(o.data.vertices[i].co)) for i in ids],'face_probes':hits}
 (REV/(n+'_rework_contacts.json')).write_text(json.dumps(out,indent=2));sys.stdout.flush();os._exit(0)
except Exception:
 import traceback
 traceback.print_exc();sys.stdout.flush();sys.stderr.flush();os._exit(1)
