import bpy,addon_utils,json,sys,os
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
data=ROOT/'work/mpfb';data.mkdir(parents=True,exist_ok=True)
prefs=bpy.context.preferences.addons.get('bl_ext.user_default.mpfb')
if prefs:prefs.preferences.mpfb_user_data=str(data)
addon_utils.enable('bl_ext.user_default.mpfb',default_set=False)
from bl_ext.user_default.mpfb.services.humanservice import HumanService
from bl_ext.user_default.mpfb.services.targetservice import TargetService
s=json.loads((ROOT/'specs/Member_B.json').read_text());macro=TargetService.get_default_macro_info_dict();macro.update(s['macro'])
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete()
b=HumanService.create_human(macro_detail_dict=macro,feet_on_ground=True,scale=.1);r=HumanService.add_builtin_rig(b,'game_engine',import_weights=True)
a=Path('/media/hsn548/F2BAA4BCBAA47F2B/AI_Tools/makehuman_system_assets_cc0')
c=HumanService.add_mhclo_asset(str(a/'clothes'/s['clothes']/(s['clothes']+'.mhclo')),b,asset_type='Clothes',subdiv_levels=0,material_type='MAKESKIN')
bpy.context.view_layer.update()
print('@@JSON@@'+json.dumps({'mods':[(m.name,m.type,getattr(m,'vertex_group',None),getattr(m,'invert_vertex_group',None)) for m in b.modifiers],'groups':[g.name for g in b.vertex_groups],'bones':[(x.name,list(x.head_local),list(x.tail_local)) for x in r.data.bones], 'bounds':[[min(v.co[i] for v in c.data.vertices),max(v.co[i] for v in c.data.vertices)] for i in range(3)]}))
sys.stdout.flush();os._exit(0)
