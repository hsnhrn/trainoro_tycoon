import bpy,bmesh,sys,os,json
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent));from build_character import shells
ob=bpy.data.objects['Coach_A_Mesh'];bm=bmesh.new();bm.from_mesh(ob.data);uv=bm.loops.layers.uv.active;out=[]
for island in shells(bm):
 if len(island) not in [697,276]:continue
 faces={f for v in island for f in v.link_faces};pts=[l[uv].uv for f in faces for l in f.loops];out.append({'vertices':len(island),'uv_min':[min(p[i] for p in pts) for i in range(2)],'uv_max':[max(p[i] for p in pts) for i in range(2)]})
print('@@JSON@@'+json.dumps(out));sys.stdout.flush();os._exit(0)
