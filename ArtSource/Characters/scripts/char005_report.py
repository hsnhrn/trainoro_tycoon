"""Summarize actual CHAR-005 Blender checks and label review sheets (host Python)."""
import json,hashlib
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
ROOT=Path(__file__).resolve().parents[1];REV=ROOT/'review/char005';NAMES=['Member_A_v2','Member_B','Member_C','Member_D','Member_E']
def label(source,title,rows=None,columns=None):
    im=Image.open(source).convert('RGB');canvas=Image.new('RGB',(im.width+130,im.height+65),(38,43,51));canvas.paste(im,(130,65));d=ImageDraw.Draw(canvas)
    fontpath=Path('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf')
    font=ImageFont.truetype(str(fontpath),16) if fontpath.exists() else ImageFont.load_default()
    d.text((12,8),title,fill='white',font=font)
    if columns:
        for i,col in enumerate(columns):d.text((140+i*im.width//len(columns),40),col,fill='white',font=font)
    if rows:
        for i,row in enumerate(rows):d.text((8,80+i*im.height//len(rows)),row,fill='white',font=font)
    canvas.save(source.with_name(source.stem+'_labelled.png'))
def main():
    result={'bodies':{},'units':'metres','all_success':True,'review_directory':'ArtSource/Characters/review/char005'}
    for name in NAMES:
        build=json.loads((REV/(name+'_build.json')).read_text());checks=json.loads((REV/(name+'_checks.json')).read_text());fbx=json.loads((REV/(name+'_fbx.json')).read_text());path=ROOT/'export'/name
        errors={n:r['qa']['errors'] for n,r in checks['outfits'].items() if r['qa']['errors']};vv=max(r['max_visible_vertex_samples'] for r in checks['outfits'].values());vf=max(r['max_visible_face_samples'] for r in checks['outfits'].values());raw=max(r['max_poke_vertices'] for r in checks['outfits'].values())
        textures={}
        for suffix in ['_Atlas','_Outfits','_OutfitsMask']:
            p=path/(name+suffix+'.png');im=Image.open(p);textures[suffix]={'size':list(im.size),'mode':im.mode,'bytes':p.stat().st_size}
        atlas_unchanged=(path/(name+'_Atlas.png')).read_bytes()==(ROOT/'work/char005_inputs'/(name+'_Atlas.png')).read_bytes()
        import numpy as np
        mask=np.asarray(Image.open(path/(name+'_OutfitsMask.png')));mask_checks={'B_unused':not bool(mask[:,:,2].any()),'street_untinted':not bool(mask[512:1024,0:512].any()),'R_pixels':int(np.count_nonzero(mask[:,:,0])),'G_pixels':int(np.count_nonzero(mask[:,:,1])),'overlapping_RG_pixels':int(np.count_nonzero((mask[:,:,0]>0)&(mask[:,:,1]>0)))}
        required=[]
        for suffix in ['Street','Sport1','Sport2','Sport3']:
            stem=name+'_Outfit_'+suffix
            required += [REV/(stem+'_'+v+'.png') for v in ['front','side','back']]
            required += [REV/(stem+'_'+pose+'_'+view+'.png') for pose in ['walk','idle','sit','rally','locker','shoe_tying'] for view in ['front','back']]
        required += [REV/(name+'_Outfit_Sport'+str(k)+'_colour_'+str(c)+'.png') for k in [1,2,3] for c in [0,1,2]]
        missing=[str(p) for p in required if not p.exists()]
        outfits_rgb=np.asarray(Image.open(path/(name+'_Outfits.png')))
        fabric=outfits_rgb[:,:,:3][(mask[:,:,0]>0)|(mask[:,:,1]>0)]
        mask_checks['masked_fabric_max_channel_difference']=int(np.ptp(fabric.astype(int),axis=1).max())
        success=not(errors or vv or vf or fbx['bone_differences'] or missing) and build['body_triangles']+max(build['outfits'].values())<=10000 and max(build['outfits'].values())<=4000 and mask_checks['masked_fabric_max_channel_difference']==0 and atlas_unchanged and mask_checks['B_unused'] and mask_checks['street_untinted'] and fbx['materials']==2 and fbx['max_weights']<=4
        files={str(p.relative_to(ROOT)):p.stat().st_size for p in [ROOT/(name+'.blend'),path/(name+'.fbx'),*[path/(name+s+'.png') for s in ['_Atlas','_Outfits','_OutfitsMask']]]}
        result['bodies'][name]={'body_triangles':build['body_triangles'],'outfit_triangles':build['outfits'],'largest_visible_triangles':build['body_triangles']+max(build['outfits'].values()),'dimensions_m':build['dimensions_m'],'bones':fbx['bone_count'],'bone_differences':fbx['bone_differences'],'materials':fbx['materials'],'max_weights':fbx['max_weights'],'textures':textures,'body_atlas_byte_identical':atlas_unchanged,'mask':mask_checks,'pose_samples_per_outfit':checks['pose_samples'],'qa_errors':errors,'qa_warnings':{n:r['qa']['warnings'] for n,r in checks['outfits'].items()},'max_raw_volume_exit_vertices':raw,'max_visible_exit_vertices':vv,'max_visible_exit_face_samples':vf,'files_bytes':files,'required_review_shots':len(required),'missing_review_shots':missing,'pass':success}
        result['all_success'] &= success
        if (REV/(name+'_sport_colours.png')).exists():
            label(REV/(name+'_sport_colours.png'),name+' | shader HSV tint examples',['Sport 1','Sport 2','Sport 3'],['Navy / white','Yellow / black','Teal / orange'])
            for s in ['Street','Sport1','Sport2','Sport3']:
                stem=name+'_Outfit_'+s
                label(REV/(stem+'_turntable.png'),name+' | '+s,columns=['Front','Side','Back'])
                label(REV/(stem+'_poses.png'),name+' | '+s+' | game poses',['Walk','Idle','Sit','Rally','Locker','Shoe tying'],['Front','Back / above'])
    (ROOT/'review/char005_checks.json').write_text(json.dumps(result,indent=2));print(json.dumps(result,indent=2));assert result['all_success'],'See real failures in char005_checks.json'
if __name__=='__main__':main()
