import bpy,bmesh,sys,os,json
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent));from build_character import shells
out={}
for o in bpy.data.objects:
 if o.type!='MESH' or o.name.endswith('_Mesh'):continue
 if 'scalp' in o.vertex_groups:
  gi=o.vertex_groups['scalp'].index;vs=[v for v in o.data.vertices if any(g.group==gi and g.weight>.1 for g in v.groups)];out['scalp']={'count':len(vs),'bounds':[[min(v.co[k] for v in vs),max(v.co[k] for v in vs)] for k in range(3)]}
 if 'casualsuit' in o.name:
  bm=bmesh.new();bm.from_mesh(o.data);bm.verts.ensure_lookup_table();out[o.name]=[{'size':len(s),'bounds':[[min(v.co[k] for v in s),max(v.co[k] for v in s)] for k in range(3)]} for s in shells(bm)];bm.free()
print('@@JSON@@'+json.dumps(out));sys.stdout.flush();os._exit(0)
