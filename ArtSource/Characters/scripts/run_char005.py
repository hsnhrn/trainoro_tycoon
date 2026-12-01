"""Serial CHAR-005 build/review/export driver. Waits for every Blender child to exit.
python3 ArtSource/Characters/scripts/run_char005.py --names Member_A_v2
--regenerate-inputs rebuilds CHAR-004 snapshots from the original MPFB specs first.
"""
import argparse,json,subprocess,shutil,sys,time
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
BLENDER='/media/hsn548/F2BAA4BCBAA47F2B/AI_Tools/Blender/blender-5.2.3-linux-x64/blender'
NAMES=['Member_A_v2','Member_B','Member_C','Member_D','Member_E']
def call(script,args,log):
    start=time.monotonic()
    with log.open('w') as stream:
        r=subprocess.run([BLENDER,'-b','-t','2','--python-exit-code','1','-P',str(ROOT/'scripts'/script),'--',*args],stdout=stream,stderr=subprocess.STDOUT,timeout=900)
    record={'script':script,'arguments':args,'exit_code':r.returncode,'seconds':round(time.monotonic()-start,2)}
    with (ROOT/'review/char005/process_exits.jsonl').open('a') as f:f.write(json.dumps(record)+'\n')
    print(record,flush=True)
    if r.returncode:raise RuntimeError('Blender failed; see '+str(log))
def main():
    p=argparse.ArgumentParser();p.add_argument('--names',nargs='+',default=NAMES);p.add_argument('--stages',nargs='+',default=['build','numbers','verify','renderStreet','renderSport1','renderSport2','renderSport3','renderColours']);p.add_argument('--regenerate-inputs',action='store_true');a=p.parse_args()
    rev=ROOT/'review/char005';rev.mkdir(exist_ok=True)
    for name in a.names:
        if a.regenerate_inputs or not (ROOT/'work/char005_inputs'/(name+'.blend')).exists():
            if not (ROOT/'review/cloth_pose_sources.json').exists():call('extract_cloth_poses.py',[],rev/'source_pose_extraction.log')
            folder=ROOT/'work/char005_inputs';out=folder/name;out.mkdir(exist_ok=True)
            call('build_character.py',['--spec',str(ROOT/'specs'/(name+'.json')),'--save',str(folder/(name+'.blend')),'--export_dir',str(out)],rev/(name+'_source.log'))
            for ext in ['.fbx','_Atlas.png']:shutil.copyfile(out/(name+ext),folder/(name+ext))
        for stage in a.stages:
            script='char005_street_rework.py' if stage=='build' and (ROOT/'work/char005_rework_inputs'/(name+'.blend')).exists() else 'char005_outfits.py'
            args=['--name',name] if script=='char005_street_rework.py' else ['--name',name,'--stage',stage]
            call(script,args,rev/(name+'_'+stage+'.log'))
            if stage=='numbers':
                report=json.loads((rev/(name+'_checks.json')).read_text())
                failures={n:{'qa':r['qa']['errors'],'visible_vertices':r['max_visible_vertex_samples'],'raw_volume_exit_vertices':r['max_poke_vertices'],'visible_faces':r['max_visible_face_samples']} for n,r in report['outfits'].items() if not r['qa']['pass'] or r['max_visible_vertex_samples'] or r['max_visible_face_samples']}
                if failures:print(json.dumps(failures,indent=2),flush=True);raise RuntimeError('Clearance or QA requires fitting')
if __name__=='__main__':main()
