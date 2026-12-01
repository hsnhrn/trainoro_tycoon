"""One body at a time; each Blender subprocess exits before the next starts."""
import argparse,json
from run_char005 import ROOT,NAMES,call
p=argparse.ArgumentParser();p.add_argument('--names',nargs='+',default=NAMES);p.add_argument('--stages',nargs='+',default=['build','numbers','contract','verify','renderStreet']);a=p.parse_args();rev=ROOT/'review/char005'
for name in a.names:
 for stage in a.stages:
  script='char005_street_rework.py' if stage in ['build','contract'] else 'char005_outfits.py'
  args=['--name',name,'--stage',stage]
  call(script,args,rev/(name+'_rework_'+stage+'.log'))
  if stage=='numbers':
   r=json.loads((rev/(name+'_checks.json')).read_text())
   failed={n:{'errors':v['qa']['errors'],'visible_vertices':v['max_visible_vertex_samples'],'visible_faces':v['max_visible_face_samples']} for n,v in r['outfits'].items() if not v['qa']['pass'] or v['max_visible_vertex_samples'] or v['max_visible_face_samples']}
   if failed:raise RuntimeError(json.dumps(failed,indent=2))
