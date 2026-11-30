"""Host orchestration for CHAR-004. Serial Blender processes to keep mobile-art QA within RAM.
python3 ArtSource/Characters/scripts/run_cloth_hair_fixes.py --stage all
"""
import argparse,json,hashlib,shutil,subprocess
from pathlib import Path
from run_sportswear_batch import ROOT,NAMES,call

def main():
    p=argparse.ArgumentParser();p.add_argument('--stage',choices=['build','numbers','render','heads','verify','all'],default='all');p.add_argument('--names',nargs='+',default=NAMES);a=p.parse_args()
    (ROOT/'review').mkdir(parents=True,exist_ok=True)
    baseline=ROOT/'review/char004_before';baseline.mkdir(exist_ok=True)
    for name in NAMES:
        file=name+'_ClothMask.png';source=ROOT/'export'/name/file
        if source.exists() and not (baseline/file).exists():shutil.copyfile(source,baseline/file)
    if a.stage in ['build','all']:
        call('extract_cloth_poses.py',[],'cloth_pose_extraction.json')
        for name in a.names:call('build_character.py',['--spec',str(ROOT/'specs'/(name+'.json')),'--save',str(ROOT/(name+'.blend')),'--export_dir',str(ROOT/'export'/name)],name+'_run.json')
    if a.stage in ['numbers','render','all']:
        call('extract_cloth_poses.py',[],'cloth_pose_extraction.json')
        for name in a.names:
            args=['--name',name]+(['--numbers-only'] if a.stage=='numbers' else [])
            call('check_cloth_hair.py',args,name+'_char004_review_run.json',ROOT/(name+'.blend'))
            report=json.loads((ROOT/'review'/(name+('_poke_check.json' if a.stage=='numbers' else '_cloth_check.json'))).read_text())
            assert report['max_poke_through_vertices']==0,(name,report['max_poke_through_vertices'])
            assert report['max_visible_face_poke_samples']==0,(name,'visible face interiors',report['max_visible_face_poke_samples'])
    if a.stage in ['heads','all']:call('check_cloth_hair.py',['--heads'],'heads_review_run.json')
    if a.stage in ['verify','all']:
        call('verify_sportswear.py',[],'verification_run.json')
        for name in NAMES:
            filename=name+'_ClothMask.png';before=(ROOT/'review/char004_before'/filename).read_bytes();after=(ROOT/'export'/name/filename).read_bytes();assert before==after,name+' tint mask changed'
        print('All seven role-mask PNGs byte-identical to CHAR-003.',flush=True)
    if a.stage=='all':subprocess.run(['python3',str(ROOT/'scripts/label_cloth_reviews.py')],check=True)
if __name__=='__main__':main()
