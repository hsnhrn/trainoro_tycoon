"""Print coplanar QA sample coordinates, without altering the QA gate."""
import bpy,sys,os
from pathlib import Path
root=Path(__file__).resolve().parents[1]
p=Path('/home/hsn548/.claude/plugins/cache/blender-agent-skills/blender-agent-skills/1.1.0/skills/blender-asset-qa/scripts/qa_check.py')
sys.path.insert(0,str(p.parent))
s=p.read_text();s=s.replace('    zf = _describe(zf_pairs)','    for i,j in sorted(zf_pairs):\n        print("PAIR", obs[tri_meta[i][0]].name, obs[tri_meta[j][0]].name, "A", [tuple(round(x,4) for x in verts[k]) for k in tris[i]], "B", [tuple(round(x,4) for x in verts[k]) for k in tris[j]], flush=True)\n    zf = _describe(zf_pairs)')
d={'__name__':'diagnose_qa','__file__':str(p)};exec(compile(s,str(p),'exec'),d)
for n in ['Annex_Entrance','Annex_Partition_Door','TrophyCabinet','LockerBank']:d['run'](objects=[c.name for c in bpy.data.objects[n].children],profile='game')
sys.stdout.flush();sys.stderr.flush();os._exit(0)
