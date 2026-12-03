"""Assemble ART-005 rendered model thumbnails and verify output completeness."""
from pathlib import Path
import json
from PIL import Image, ImageDraw
BASE=Path(__file__).resolve().parents[1]
REVIEW=BASE/'review/art005'

def run():
    metrics=json.loads((REVIEW/'metrics.json').read_text())
    sheet=Image.new('RGB',(1800,1900),(34,40,47));draw=ImageDraw.Draw(sheet)
    files=[]
    for i,(name,m) in enumerate(metrics.items()):
        left=20+(i%4)*450;top=20+(i//4)*470
        image=Image.open(REVIEW/(name+'_three_quarter.png')).convert('RGB')
        image=image.resize((410,410),Image.Resampling.LANCZOS)
        sheet.paste(image,(left,top))
        draw.text((left,top+416),name,fill=(240,242,245),font_size=21)
        draw.text((left,top+442),f'{m["triangles"]} tris | {len(m["materials"])} materials',fill=(185,199,210),font_size=17)
        paths=[BASE/'export'/(name+'.fbx')]+[REVIEW/(name+s+'.png') for s in ['', '_front','_right','_three_quarter']]
        assert all(p.exists() and p.stat().st_size>0 for p in paths),name
        files.extend(str(p.relative_to(BASE)) for p in paths)
    sheet.save(REVIEW/'models_overview.png')
    qa=json.loads((REVIEW/'qa.json').read_text())
    fbx=json.loads((REVIEW/'fbx_roundtrip.json').read_text())
    textures=json.loads((BASE/'textures/texture_manifest.json').read_text())
    assert len(metrics)==16 and len(textures)==6
    assert all(r['pass'] and not r['errors'] and not r['warnings'] for r in qa.values())
    assert all(r['passed'] for r in fbx.values())
    for name in textures:
        image=Image.open(BASE/'textures'/(name+'.png'))
        assert image.size==(512,512) and image.mode=='RGB'
    result=dict(passed=True,models=16,fbx_files=16,individual_model_reviews=48,model_sheets=16,
                textures=6,total_triangles=sum(m['triangles'] for m in metrics.values()),
                fbx_total_bytes=sum((BASE/'export'/(n+'.fbx')).stat().st_size for n in metrics),
                texture_total_bytes=sum(t['file_bytes'] for t in textures.values()),
                qa_errors=0,qa_warnings=0,files=files)
    (REVIEW/'delivery_check.json').write_text(json.dumps(result,indent=2))
    print(json.dumps({k:v for k,v in result.items() if k!='files'},indent=2))

if __name__=='__main__':run()
