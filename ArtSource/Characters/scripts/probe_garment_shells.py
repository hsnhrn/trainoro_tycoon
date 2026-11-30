import bpy,bmesh,json,sys,os
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent));from build_character import shells
out={}
for o in bpy.data.objects:
 if o.type!='MESH' or 'casualsuit' not in o.name or o.name.endswith('_Mesh'):continue
 bm=bmesh.new();bm.from_mesh(o.data);bm.verts.ensure_lookup_table();out[o.name]=[{'verts':len(s),'indices':[min(v.index for v in s),max(v.index for v in s)],'bounds':[[min(v.co[i] for v in s),max(v.co[i] for v in s)] for i in range(3)]} for s in shells(bm)];bm.free()
print('@@JSON@@'+json.dumps(out));sys.stdout.flush();os._exit(0)
