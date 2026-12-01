"""Fast rest-pose game QA for geometry iterations; full pose QA remains mandatory."""
import bpy,sys,os,json
from pathlib import Path
try:
 root=Path(__file__).resolve().parents[1];sys.path.insert(0,str(root/'scripts'));from char005_outfits import HELPERS,reset
 sys.path.insert(0,str(HELPERS/'blender-asset-qa/scripts'));import qa_check
 n=sys.argv[-1];bpy.ops.wm.open_mainfile(filepath=str(root/(n+'.blend')));reset(bpy.data.objects[n]);report=qa_check.run(objects=[n+'_Body',n+'_Outfit_Street'],profile='game');(root/'review/char005'/(n+'_quick_gate.json')).write_text(json.dumps(report,indent=2));print(json.dumps({'errors':report['errors'],'pass':report['pass']}));sys.stdout.flush();sys.stderr.flush();os._exit(0)
except Exception:
 import traceback;traceback.print_exc();sys.stdout.flush();sys.stderr.flush();os._exit(1)
