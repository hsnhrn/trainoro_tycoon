"""Serial, measured seam fitting; saves calibration in the reproducible rework spec."""
import argparse,json
from run_char005 import ROOT,call
p=argparse.ArgumentParser();p.add_argument('--name',required=True);p.add_argument('--iterations',type=int,default=8);a=p.parse_args();n=a.name;rev=ROOT/'review/char005';specfile=ROOT/'specs/char005_street_rework.json'
for iteration in range(a.iterations):
 call('char005_street_rework.py',['--name',n],rev/(n+'_rework_build.log'))
 call('char005_outfits.py',['--name',n,'--stage','numbers'],rev/(n+'_rework_numbers.log'))
 report=json.loads((rev/(n+'_checks.json')).read_text());v=report['outfits'][n+'_Outfit_Street']
 print('FIT',iteration,'triangles',json.loads((rev/(n+'_rework_build.json')).read_text())['street_triangles'],'QA',v['qa']['errors'],'visible',v['max_visible_vertex_samples'],v['max_visible_face_samples'],flush=True)
 if v['qa']['errors']:raise RuntimeError('QA errors require geometric correction: '+str(v['qa']['errors']))
 if not(v['max_visible_vertex_samples'] or v['max_visible_face_samples']):break
 call('char005_rework_diagnose.py',[n],rev/(n+'_rework_diagnose.log'))
 data=json.loads((rev/(n+'_rework_contacts.json')).read_text());spec=json.loads(specfile.read_text());old=spec.get(n,{});verts=set(old.get('seam_vertices',[]));faces={tuple(x) for x in old.get('seam_faces',[])};force=set(old.get('force_seam_vertices',[]));before=len(verts)+len(faces)+len(force)
 for label,contact in data.items():
  if label=='coplanar':continue
  verts.update(i for i,co in contact['outside']);faces.update(tuple(x['vertices']) for x in contact.get('face_probes',[]))
 forced_faces={tuple(x) for x in old.get('force_seam_faces',[])};multi_axis={tuple(x) for x in old.get('multi_axis_faces',[])}
 if len(verts)+len(faces)+len(force)==before:
  previous=len(forced_faces)+len(force)
  for contact in data.values():
   force.update(i for i,co in contact['outside']);forced_faces.update(tuple(x['vertices']) for x in contact.get('face_probes',[]))
  if len(forced_faces)+len(force)==previous:
   previous=len(multi_axis)
   for contact in data.values():multi_axis.update(tuple(x['vertices']) for x in contact.get('face_probes',[]))
   if len(multi_axis)==previous:raise RuntimeError('Existing facing does not cover its calibration; inspect skinning before continuing')
 spec[n]={**old,'seam_vertices':sorted(verts),'seam_faces':[list(x) for x in sorted(faces)],'force_seam_vertices':sorted(force),'force_seam_faces':[list(x) for x in sorted(forced_faces)],'multi_axis_faces':[list(x) for x in sorted(multi_axis)]};specfile.write_text(json.dumps(spec,indent=2));print('CALIBRATION',n,len(verts),len(faces),flush=True)
else:raise RuntimeError('Fit iteration limit reached; final checks not claimed')
call('char005_street_rework.py',['--name',n,'--stage','contract'],rev/(n+'_rework_contract.log'))
call('char005_outfits.py',['--name',n,'--stage','verify'],rev/(n+'_rework_verify.log'))
call('char005_outfits.py',['--name',n,'--stage','renderStreet'],rev/(n+'_rework_renderStreet.log'))
