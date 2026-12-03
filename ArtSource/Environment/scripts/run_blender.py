"""Run ART-005 Blender stages sequentially, wait for exit, record time/return code.
Use: python3 run_blender.py build [review verify]. Never starts the next stage on failure.
"""
from pathlib import Path
import json, os, subprocess, sys, time
BASE=Path(__file__).resolve().parents[1]
BLENDER='/media/hsn548/F2BAA4BCBAA47F2B/AI_Tools/Blender/blender-5.2.3-linux-x64/blender'
REVIEW=BASE/'review/art005'
REVIEW.mkdir(parents=True,exist_ok=True)
report_path=REVIEW/'process_runs.json'
reports=json.loads(report_path.read_text()) if report_path.exists() else []
for mode in sys.argv[1:] or ['build']:
    assert mode in ('build','review','verify')
    start=time.monotonic()
    env=os.environ.copy();env['PYTHONDONTWRITEBYTECODE']='1'
    command=[BLENDER,'-b','-noaudio','--threads','2','--python-exit-code','1',
             '-P',str(BASE/'scripts/build_environment.py'),'--','--mode',mode]
    with (REVIEW/(mode+'.log')).open('w') as log:
        proc=subprocess.Popen(command,stdout=log,stderr=subprocess.STDOUT,env=env)
        try: code=proc.wait(timeout=180 if mode=='review' else 120)
        except subprocess.TimeoutExpired:
            proc.terminate()
            try: proc.wait(timeout=5)
            except subprocess.TimeoutExpired: proc.kill();proc.wait()
            code=124
    row=dict(mode=mode,return_code=code,wall_seconds=round(time.monotonic()-start,2),
             blender_child_waited=True,blender_exited=proc.poll() is not None)
    reports.append(row);report_path.write_text(json.dumps(reports,indent=2))
    print(json.dumps(row),flush=True)
    if code: raise SystemExit(code)
