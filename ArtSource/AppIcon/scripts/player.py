"""A full-detail MakeHuman player for the icon (CC0 assets through MPFB). make(spec) -> (rig, {part: object})."""
import bpy, addon_utils, tempfile
from pathlib import Path
ASSETS = Path("/media/hsn548/F2BAA4BCBAA47F2B/AI_Tools/makehuman_system_assets_cc0")

SPECS = {
    'man': dict(macro=dict(gender=1, age=.48, muscle=.62, weight=.45, height=.6, proportions=.85, race=dict(african=.1, asian=.15, caucasian=.75)),
                skin='young_caucasian_male', hair='short04', clothes='male_casualsuit04', eyebrows='eyebrow001', lashes='eyelashes01'),
    'woman': dict(macro=dict(gender=0, age=.46, muscle=.55, weight=.45, height=.5, proportions=.9, race=dict(african=.1, asian=.2, caucasian=.7)),
                  skin='young_caucasian_female', hair='ponytail01', clothes='female_casualsuit02', eyebrows='eyebrow008', lashes='eyelashes02'),
    'man2': dict(macro=dict(gender=1, age=.46, muscle=.65, weight=.45, height=.6, proportions=.9, race=dict(african=.65, asian=.1, caucasian=.25)),
                 skin='young_african_male', hair='short01', clothes='male_casualsuit04', eyebrows='eyebrow006', lashes='eyelashes01'),
    'man3': dict(macro=dict(gender=1, age=.47, muscle=.6, weight=.42, height=.6, proportions=.9, race=dict(african=.05, asian=.35, caucasian=.6)),
                 skin='young_caucasian_male2', hair='short03', clothes='male_casualsuit04', eyebrows='eyebrow001', lashes='eyelashes01'),
}
SMILE = {'mouth-corner-puller': .9, 'eyebrows-left-up': .35, 'eyebrows-right-up': .35, 'eye-left-slit': .1, 'eye-right-slit': .1}

def make(spec):
    prefs = bpy.context.preferences.addons.get('bl_ext.user_default.mpfb')
    if prefs: prefs.preferences.mpfb_user_data = tempfile.mkdtemp()
    addon_utils.enable("bl_ext.user_default.mpfb", default_set=False)
    import bl_ext.user_default.mpfb as mpfb
    from bl_ext.user_default.mpfb.services.humanservice import HumanService
    from bl_ext.user_default.mpfb.services.targetservice import TargetService
    s = SPECS[spec]; m = TargetService.get_default_macro_info_dict(); m.update(s['macro'])
    body = HumanService.create_human(macro_detail_dict=m, feet_on_ground=True, scale=.1)
    units = Path(mpfb.__file__).parent / 'data/targets/expression/units/caucasian'
    for k, w in {**SMILE, **s.get('face', {})}.items(): TargetService.load_target(body, str(units / f'{k}.target.gz'), weight=w, name=k)
    rig = HumanService.add_builtin_rig(body, "game_engine", import_weights=True)
    HumanService.set_character_skin(str(ASSETS / 'skins' / s['skin'] / f"{s['skin']}.mhmat"), body, skin_type="ENHANCED_SSS")
    parts = {'skin': body}
    for part, kind, a in (('eyes', 'eyes', 'high-poly'), ('eyebrows', 'eyebrows', s['eyebrows']), ('lashes', 'eyelashes', s['lashes']), ('teeth', 'teeth', 'teeth_base'),
                          ('hair', 'hair', s['hair']), ('clothes', 'clothes', s['clothes'])):
        parts[part] = HumanService.add_mhclo_asset(str(ASSETS / kind / a / f'{a}.mhclo'), body, asset_type=kind.capitalize(), subdiv_levels=2, material_type="MAKESKIN")
    sub = body.modifiers.new('Smooth', 'SUBSURF'); sub.levels = 1; sub.render_levels = 2
    return rig, parts
