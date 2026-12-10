"""Host-side CHAR-003 orchestration; each build gets a fresh MPFB-enabled process.
python3 .../run_sportswear_batch.py --stage build|review|lineup|all [--names ...]
"""
from pathlib import Path
import argparse,subprocess,os,json,ast
ROOT=Path(__file__).resolve().parents[1]
HELP=Path.home()/'.claude/plugins/cache/blender-agent-skills/blender-agent-skills/1.1.0/skills'
NAMES=['Member_A_v2','Member_B','Member_C','Member_D','Member_E','Coach_A','Coach_B']
WORK_NAMES=['Staff_A','Staff_B']
BLENDER='/media/hsn548/F2BAA4BCBAA47F2B/AI_Tools/Blender/blender-5.2.3-linux-x64/blender'
def call(script,args,log,blend=None):
    for source in (ROOT/'scripts').glob('*.py'):ast.parse(source.read_text())
    env=os.environ.copy();env['BLENDER_EXE']=BLENDER
    cmd=['python3',str(HELP/'blender-core/scripts/run_in_blender.py'),'--user-prefs']
    if blend:cmd+=['--blend',str(blend)]
    cmd+=[str(ROOT/'scripts'/script),'--']+args
    p=subprocess.run(cmd,env=env,text=True,capture_output=True)
    (ROOT/'review'/log).write_text(p.stdout+p.stderr)
    if p.returncode:raise RuntimeError(f'{script}: exit {p.returncode}; see {log}')
    print(log,flush=True)
def main():
    p=argparse.ArgumentParser();p.add_argument('--stage',choices=['build','review','lineup','verify','all'],default='all');p.add_argument('--names',nargs='+',default=NAMES);a=p.parse_args();(ROOT/'review').mkdir(exist_ok=True)
    work = any(name in WORK_NAMES for name in a.names)
    if work and any(name not in WORK_NAMES for name in a.names):
        p.error('Run maintenance workers as a separate batch.')
    if a.stage in ['build','all']:
        for name in a.names:call('build_character.py',['--spec',str(ROOT/'specs'/(name+'.json')),'--save',str(ROOT/(name+'.blend')),'--export_dir',str(ROOT/'export'/name)],name+'_run.json')
    if work:
        (ROOT/'work/char007').mkdir(parents=True, exist_ok=True)
        if a.stage in ['review', 'all']:
            call('render_workwear.py', ['--names', *a.names], 'workwear_render_run.json')
        if a.stage in ['lineup', 'all']:
            call('render_workwear.py', ['--lineup'], 'workwear_lineup_run.json')
        if a.stage in ['verify', 'all']:
            call('verify_sportswear.py', ['--names', *a.names], 'workwear_verify_run.json')
        return
    if a.stage in ['review','all']:
        call('extract_review_poses.py',[],'pose_extraction_run.json')
        for name in a.names:call('render_sportswear.py',['--name',name],name+'_render_run.json',ROOT/(name+'.blend'))
    if a.stage in ['lineup','all']:call('render_sportswear.py',['--lineup'],'lineup_run.json')
    if a.stage in ['verify','all']:call('verify_sportswear.py',[],'verification_run.json')
if __name__=='__main__':main()
