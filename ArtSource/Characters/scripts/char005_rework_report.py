"""Summarize measured Street-only rework and preservation contracts."""
import json,hashlib
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
ROOT=Path(__file__).resolve().parents[1];REV=ROOT/'review/char005';NAMES=['Member_A_v2','Member_B','Member_C','Member_D','Member_E']
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def main():
 result={'bodies':{},'pass':True,'scope':'Street rework only','poses_per_outfit':50,'qa_combinations':20}
 for n in NAMES:
  build=json.loads((REV/(n+'_rework_build.json')).read_text());checks=json.loads((REV/(n+'_checks.json')).read_text());contract=json.loads((REV/(n+'_rework_contract.json')).read_text());street=checks['outfits'][n+'_Outfit_Street'];folder=ROOT/'export'/n
  failures={name:v['qa']['errors'] for name,v in checks['outfits'].items() if v['qa']['errors'] or v['max_visible_vertex_samples'] or v['max_visible_face_samples']}
  fbx=json.loads((REV/(n+'_fbx.json')).read_text())
  ok=not failures and all(v for k,v in contract.items() if isinstance(v,bool)) and build['body_plus_street']<=10000 and build['street_triangles']<=4000 and fbx['armatures']==1 and fbx['bone_count']==53 and fbx['materials']==2 and fbx['max_weights']<=4
  out={'body_triangles':build['body_triangles'],'street_triangles':build['street_triangles'],'body_plus_street':build['body_plus_street'],'sports_triangles':{k:v for k,v in json.loads((REV/(n+'_build.json')).read_text())['outfits'].items() if 'Sport' in k},'jacket':build['jacket'],'qa_errors':failures,'qa_warnings':street['qa']['warnings'],'max_raw_volume_exit_vertices':street['max_poke_vertices'],'max_visible_vertices':street['max_visible_vertex_samples'],'max_visible_face_probes':street['max_visible_face_samples'],'eligible_skin_vertices':street['eligible_skin_vertices'],'skin_face_probes':street['face_probes'],'contract':{k:v for k,v in contract.items() if k!='comparisons'},'files':{},'pass':ok}
  for p in [ROOT/(n+'.blend'),folder/(n+'.fbx'),*[folder/(n+s+'.png') for s in ['_Atlas','_Outfits','_OutfitsMask']]]:
   data={'bytes':p.stat().st_size,'sha256':sha(p)}
   if p.suffix=='.png':data['size']=list(Image.open(p).size)
   out['files'][str(p.relative_to(ROOT))]=data
  out['accepted_sources']={p.name:{'bytes':p.stat().st_size,'sha256':sha(p)} for p in (ROOT/'work/char005_rework_inputs').glob(n+'*')}
  result['bodies'][n]=out;result['pass'] &= ok
 result['jacket_bodies']=sum(v['jacket'] for v in result['bodies'].values());result['pass'] &= result['jacket_bodies']>=2
 (ROOT/'review/char005_rework_checks.json').write_text(json.dumps(result,indent=2));print(json.dumps(result,indent=2));assert result['pass']
 font=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf',14);canvas=Image.new('RGB',(1600,960),(38,43,51));draw=ImageDraw.Draw(canvas)
 for i,n in enumerate(NAMES):
  picture=Image.open(REV/(n+'_Outfit_Street_front.png')).convert('RGB');canvas.paste(picture,(i*320,40));back=Image.open(REV/(n+'_Outfit_Street_back.png')).convert('RGB');canvas.paste(back,(i*320,520));draw.text((i*320+8,492),'Back | '+n,fill='white',font=font);kind='Zip jacket' if result['bodies'][n]['jacket'] else 'Fitted jumper';draw.text((i*320+8,12),n+' | '+kind,fill='white',font=font)
 canvas.save(ROOT/'review/char005_street_rework_lineup.png')
if __name__=='__main__':main()
