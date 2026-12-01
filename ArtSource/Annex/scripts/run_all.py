"""System Python orchestration: textures, build/QA/export, geometric audit, short render batches.
No parallel Blender workers. Run: python3 ArtSource/Annex/scripts/run_all.py
Optional BLENDER_EXE environment variable overrides the project-approved binary.
"""
import os,subprocess,sys
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
BLENDER=os.environ.get('BLENDER_EXE','/media/hsn548/F2BAA4BCBAA47F2B/AI_Tools/Blender/blender-5.2.3-linux-x64/blender')
def blender(script,args=(),blend=False,log='batch'):
    if subprocess.run(['pgrep','-x','blender'],stdout=subprocess.DEVNULL).returncode==0:
        raise RuntimeError('A Blender process is running. Wait until it exits; no parallel workers allowed.')
    cmd=[BLENDER,'-b']+([str(ROOT/'Annex.blend')] if blend else [])+['-t','2','--python-exit-code','1','-P',str(ROOT/'scripts'/script),'--',*args]
    print('Running '+log,flush=True)
    with (ROOT/'review'/f'{log}.log').open('w') as f:subprocess.run(cmd,stdout=f,stderr=subprocess.STDOUT,check=True)
def main():
    (ROOT/'review').mkdir(parents=True,exist_ok=True)
    subprocess.run([sys.executable,str(ROOT/'scripts/make_textures.py')],check=True)
    blender('build_annex.py',['--hard-exit'],log='build')
    blender('validate_layout.py',blend=True,log='layout_validation')
    for tag,args in [('models_0_9',['--models-only','--range','0:9']),('models_9_17',['--models-only','--range','9:17']),('texture_seats',['--tests-only']),('assembly',['--assembly-only'])]:
        blender('build_annex.py',['--render-only','--hard-exit',*args],blend=True,log=tag)
    print('Build, QA, exports, layout audit and all 62 review renders complete.',flush=True)
if __name__=='__main__':main()
